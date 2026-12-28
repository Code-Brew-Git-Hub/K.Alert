using System.Net;
using Microsoft.Extensions.Options;
using ReminderService.Contracts;

namespace ReminderService.DeliveryWorker;

internal sealed class DeliveryProcessor(
    TelegramSender telegram,
    DeliveryApiClient api,
    IOptions<DeliveryWorkerOptions> options,
    TimeProvider clock,
    ILogger<DeliveryProcessor> logger)
{
    private readonly DeliveryWorkerOptions settings = options.Value;

    public async Task ProcessAsync(DeliveryClaim claim, CancellationToken cancellationToken)
    {
        // HTTP Date has second precision. Charge the full round trip and one second for rounding.
        var lease = claim.Item.LeaseUntil - claim.ApiDate.UtcDateTime - TimeSpan.FromSeconds(1);
        if (lease - clock.GetElapsedTime(claim.RequestStarted) < settings.MinimumLeaseRemaining)
        {
            logger.LogWarning("Insufficient lease remaining for delivery {DeliveryId}.", claim.Item.DeliveryId);
            return;
        }

        var result = await telegram.SendAsync(claim.Item, cancellationToken);
        var reportDeadline = lease - settings.LeaseSafetyMargin;
        await ReportAsync(claim, result, reportDeadline, cancellationToken);
    }

    private async Task ReportAsync(DeliveryClaim claim, DeliveryResultRequest result, TimeSpan reportDeadline,
        CancellationToken cancellationToken)
    {
        var id = claim.Item.DeliveryId;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var remaining = reportDeadline - clock.GetElapsedTime(claim.RequestStarted);
            if (remaining <= TimeSpan.Zero)
                break;

            var delay = settings.ResultRetryDelay;
            try
            {
                var status = await api.ReportResultAsync(id, result, remaining, cancellationToken);
                if (status == HttpStatusCode.NoContent)
                    return;

                if (status == HttpStatusCode.Unauthorized)
                {
                    logger.LogError("Delivery API rejected service authorization for delivery {DeliveryId}.", id);
                    delay = settings.UnauthorizedRetryDelay;
                }
                else if ((int)status < 500)
                {
                    logger.LogError("Result rejected for delivery {DeliveryId} (HTTP {StatusCode}).", id, (int)status);
                    return;
                }
                else
                {
                    logger.LogWarning("Result request failed for delivery {DeliveryId} (HTTP {StatusCode}).", id,
                        (int)status);
                }
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException
                                              || (exception is OperationCanceledException &&
                                                  !cancellationToken.IsCancellationRequested))
            {
                logger.LogWarning("Result request failed for delivery {DeliveryId} ({ErrorType}).",
                    id, exception.GetType().Name);
            }

            if (delay >= reportDeadline - clock.GetElapsedTime(claim.RequestStarted))
                break;

            await Task.Delay(delay, clock, cancellationToken);
        }

        logger.LogWarning("Result for delivery {DeliveryId} could not be confirmed within the lease budget.", id);
    }
}

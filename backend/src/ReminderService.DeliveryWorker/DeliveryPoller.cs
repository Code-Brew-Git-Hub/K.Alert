using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace ReminderService.DeliveryWorker;

internal sealed class DeliveryPoller(
    DeliveryApiClient api,
    IOptions<DeliveryWorkerOptions> options,
    TimeProvider clock,
    ILogger<DeliveryPoller> logger)
{
    private readonly DeliveryWorkerOptions settings = options.Value;

    public async Task RunAsync(Func<DeliveryClaim, CancellationToken, Task> process,
        CancellationToken stoppingToken, CancellationToken processingToken)
    {
        var active = new List<Task>(settings.MaxConcurrency);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                active.RemoveAll(task => task.IsCompleted);
                if (active.Count == settings.MaxConcurrency)
                {
                    await Task.WhenAny(active).WaitAsync(stoppingToken);
                    continue;
                }

                var claims = await PollAsync(settings.MaxConcurrency - active.Count, stoppingToken);
                foreach (var claim in claims)
                {
                    stoppingToken.ThrowIfCancellationRequested();
                    active.Add(ProcessAsync(claim, process, processingToken));
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Stop claiming immediately, but allow in-flight deliveries to finish.
        }
        finally
        {
            await Task.WhenAll(active);
        }
    }

    private async Task<IReadOnlyList<DeliveryClaim>> PollAsync(int available, CancellationToken stoppingToken)
    {
        TimeSpan delay;
        try
        {
            var claims = await api.ClaimAsync(available, stoppingToken);
            if (claims.Count > 0)
                return claims;

            delay = settings.EmptyPollDelay;
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Unauthorized)
        {
            logger.LogError("Delivery API rejected service authorization (401).");
            delay = settings.UnauthorizedRetryDelay;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException
            || (exception is OperationCanceledException && !stoppingToken.IsCancellationRequested))
        {
            logger.LogWarning("Claim failed ({ErrorType}, HTTP {StatusCode}).",
                exception.GetType().Name, (exception as HttpRequestException)?.StatusCode);
            delay = settings.ClaimRetryDelay;
        }

        await Task.Delay(delay, clock, stoppingToken);
        return [];
    }

    private async Task ProcessAsync(DeliveryClaim claim, Func<DeliveryClaim, CancellationToken, Task> process,
        CancellationToken processingToken)
    {
        try
        {
            await process(claim, processingToken);
        }
        catch (OperationCanceledException) when (processingToken.IsCancellationRequested)
        {
            // The shutdown deadline has elapsed.
        }
        catch (Exception exception)
        {
            logger.LogError("Delivery {DeliveryId} attempt {AttemptCount} failed ({ErrorType}).",
                claim.Item.DeliveryId, claim.Item.AttemptCount, exception.GetType().Name);
        }
    }
}

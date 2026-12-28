using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace ReminderService.DeliveryWorker;

internal sealed class DeliveryPoller(
    DeliveryApiClient api,
    DeliveryProcessor processor,
    IOptions<DeliveryWorkerOptions> options,
    TimeProvider clock,
    ILogger<DeliveryPoller> logger) : BackgroundService
{
    private readonly CancellationTokenSource processing = new();
    private readonly DeliveryWorkerOptions settings = options.Value;

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // Stop polling now. Cancel active work only when the host's shutdown budget runs out.
        using var registration = cancellationToken.Register(processing.Cancel);
        try
        {
            await base.StopAsync(cancellationToken);
        }
        finally
        {
            processing.Cancel();
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        processing.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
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
                    active.Add(ProcessAsync(claim, processing.Token));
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
            if (settings.HeartbeatFile is { } path)
                File.WriteAllText(path, "ok");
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
                                          || (exception is OperationCanceledException &&
                                              !stoppingToken.IsCancellationRequested))
        {
            logger.LogWarning("Claim failed ({ErrorType}, HTTP {StatusCode}).",
                exception.GetType().Name, (exception as HttpRequestException)?.StatusCode);
            delay = settings.ClaimRetryDelay;
        }

        await Task.Delay(delay, clock, stoppingToken);
        return [];
    }

    private async Task ProcessAsync(DeliveryClaim claim, CancellationToken processingToken)
    {
        try
        {
            await processor.ProcessAsync(claim, processingToken);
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

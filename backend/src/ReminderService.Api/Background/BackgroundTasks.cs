using ReminderService.Application.Maintenance;
using ReminderService.Application.Scheduling;

namespace ReminderService.Api.Background;

internal sealed class BackgroundTasks(
    IServiceScopeFactory scopes,
    BackgroundTaskIntervals intervals,
    ILogger<BackgroundTasks> logger)
    : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return Task.WhenAll(
            RunAsync<ProcessDueReminders>(intervals.Scheduling, intervals.Scheduling,
                (job, ct) => job.ExecuteAsync(cancellationToken: ct), stoppingToken),
            RunAsync<PurgeSessions>(intervals.Cleanup, intervals.CleanupRetry,
                (job, ct) => job.ExecuteAsync(ct), stoppingToken),
            RunAsync<PurgeChatConnections>(intervals.Cleanup, intervals.CleanupRetry,
                (job, ct) => job.ExecuteAsync(ct), stoppingToken),
            RunAsync<PurgeDeliveryHistory>(intervals.Cleanup, intervals.CleanupRetry,
                (job, ct) => job.ExecuteAsync(ct), stoppingToken));
    }

    private async Task RunAsync<T>(TimeSpan interval, TimeSpan retryInterval, Func<T, CancellationToken, Task<int>> run,
        CancellationToken stoppingToken) where T : notnull
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var delay = interval;
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var count = await run(scope.ServiceProvider.GetRequiredService<T>(), stoppingToken);
                    if (count > 0)
                        logger.LogInformation("Background task {TaskName} processed {Count} records.", typeof(T).Name,
                            count);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(exception, "Background task {TaskName} failed.", typeof(T).Name);
                    delay = retryInterval;
                }

                await Task.Delay(delay, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}

internal sealed record BackgroundTaskIntervals(TimeSpan Scheduling, TimeSpan Cleanup, TimeSpan CleanupRetry)
{
    public static BackgroundTaskIntervals From(IConfiguration configuration)
    {
        return new BackgroundTaskIntervals(
            ReadInterval(configuration, "BackgroundTasks:SchedulingInterval", TimeSpan.FromSeconds(5)),
            ReadInterval(configuration, "BackgroundTasks:CleanupInterval", TimeSpan.FromDays(1)),
            ReadInterval(configuration, "BackgroundTasks:CleanupRetryInterval", TimeSpan.FromMinutes(1)));
    }

    private static TimeSpan ReadInterval(IConfiguration configuration, string key, TimeSpan fallback)
    {
        var interval = configuration.GetValue<TimeSpan?>(key) ?? fallback;
        if (interval < TimeSpan.FromSeconds(1) || interval > TimeSpan.FromDays(30))
            throw new InvalidOperationException($"Set {key} to a duration between one second and thirty days.");
        return interval;
    }
}

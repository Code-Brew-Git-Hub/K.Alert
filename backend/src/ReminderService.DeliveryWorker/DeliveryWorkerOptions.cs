namespace ReminderService.DeliveryWorker;

internal sealed class DeliveryWorkerOptions
{
    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromMinutes(5);
    public string? HeartbeatFile { get; set; }
    public string ApiBaseAddress { get; set; } = "";
    public string ServiceKey { get; set; } = "";
    public int MaxConcurrency { get; set; } = 1;
    public TimeSpan ClaimRequestTimeout { get; set; } = TimeSpan.FromSeconds(15);
    public TimeSpan TelegramSendTimeout { get; set; } = TimeSpan.FromSeconds(60);
    public TimeSpan ResultRequestTimeout { get; set; } = TimeSpan.FromSeconds(15);
    public TimeSpan MinimumLeaseRemaining { get; set; } = TimeSpan.FromSeconds(90);
    public TimeSpan LeaseSafetyMargin { get; set; } = TimeSpan.FromSeconds(15);
    public TimeSpan EmptyPollDelay { get; set; } = TimeSpan.FromSeconds(2);
    public TimeSpan ClaimRetryDelay { get; set; } = TimeSpan.FromSeconds(5);
    public TimeSpan ResultRetryDelay { get; set; } = TimeSpan.FromSeconds(5);
    public TimeSpan UnauthorizedRetryDelay { get; set; } = TimeSpan.FromSeconds(30);

    private static bool ValidDelay(TimeSpan delay)
    {
        return delay.TotalMilliseconds is >= 1 and <= int.MaxValue;
    }

    public bool HasValidTiming()
    {
        if (ClaimRequestTimeout <= TimeSpan.Zero || ClaimRequestTimeout.TotalMilliseconds > int.MaxValue
                                                 || TelegramSendTimeout <= TimeSpan.Zero ||
                                                 TelegramSendTimeout > TimeSpan.FromSeconds(60)
                                                 || ResultRequestTimeout <= TimeSpan.Zero ||
                                                 ResultRequestTimeout > TimeSpan.FromSeconds(15)
                                                 || MinimumLeaseRemaining <= TimeSpan.Zero ||
                                                 LeaseSafetyMargin <= TimeSpan.Zero
                                                 || !ValidDelay(EmptyPollDelay) || !ValidDelay(ClaimRetryDelay)
                                                 || !ValidDelay(ResultRetryDelay) ||
                                                 !ValidDelay(UnauthorizedRetryDelay))
            return false;

        return LeaseDuration - ClaimRequestTimeout >= MinimumLeaseRemaining
               && MinimumLeaseRemaining - LeaseSafetyMargin >= TelegramSendTimeout + ResultRequestTimeout;
    }
}

namespace ReminderService.DeliveryWorker;

internal sealed class DeliveryWorkerOptions
{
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
    public TimeSpan UnauthorizedRetryDelay { get; set; } = TimeSpan.FromSeconds(30);

    public bool HasValidTiming()
    {
        if (ClaimRequestTimeout <= TimeSpan.Zero || ClaimRequestTimeout.TotalMilliseconds > int.MaxValue
            || TelegramSendTimeout <= TimeSpan.Zero || TelegramSendTimeout > TimeSpan.FromSeconds(60)
            || ResultRequestTimeout <= TimeSpan.Zero || ResultRequestTimeout > TimeSpan.FromSeconds(15)
            || MinimumLeaseRemaining <= TimeSpan.Zero || LeaseSafetyMargin <= TimeSpan.Zero
            || EmptyPollDelay <= TimeSpan.Zero || ClaimRetryDelay <= TimeSpan.Zero
            || UnauthorizedRetryDelay <= TimeSpan.Zero)
            return false;

        return MinimumLeaseRemaining - LeaseSafetyMargin >= TelegramSendTimeout + ResultRequestTimeout;
    }
}

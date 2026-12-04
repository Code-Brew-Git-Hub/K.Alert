namespace ReminderService.Application.Deliveries;

public sealed class RetryPolicy
{
    private readonly TimeSpan[] intervals;

    public RetryPolicy(IReadOnlyList<TimeSpan>? intervals = null)
    {
        this.intervals = intervals?.ToArray() ??
        [
            TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(30), TimeSpan.FromMinutes(60)
        ];
        if (this.intervals.Length == 0 || this.intervals.Any(x => x <= TimeSpan.Zero))
            throw new ArgumentException("Задайте непустой список положительных интервалов.", nameof(intervals));
    }

    public DateTimeOffset GetNextAttemptAt(
        int attemptCount, DateTimeOffset now, int? retryAfterSeconds = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attemptCount, 1);
        if (retryAfterSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(retryAfterSeconds));

        var delay = intervals[Math.Min(attemptCount - 1, intervals.Length - 1)];
        if (retryAfterSeconds.HasValue)
        {
            var requestedDelay = TimeSpan.FromSeconds(retryAfterSeconds.Value);
            if (requestedDelay > delay)
                delay = requestedDelay;
        }

        return now.Add(delay);
    }
}

namespace ReminderService.Api.Http;

internal static class ApiTimestamp
{
    public static DateTime ToUtc(DateTimeOffset value)
    {
        // PostgreSQL persists timestamps at microsecond precision.
        var utc = value.UtcDateTime;
        return utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}

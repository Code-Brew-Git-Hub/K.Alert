using System.Globalization;

namespace ReminderService.Api.Http;

internal static class ApiTimestamp
{
    private static readonly string[] UtcFormats = ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"];

    public static bool TryParseUtc(string? raw, out DateTimeOffset value)
    {
        return DateTimeOffset.TryParseExact(raw, UtcFormats, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out value);
    }

    public static DateTime ToUtc(DateTimeOffset value)
    {
        // PostgreSQL persists timestamps at microsecond precision.
        var utc = value.UtcDateTime;
        return utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}

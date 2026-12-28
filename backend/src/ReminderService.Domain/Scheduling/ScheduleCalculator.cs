using ReminderService.Domain.Enums;

namespace ReminderService.Domain.Scheduling;

public static class ScheduleCalculator
{
    public static DateTimeOffset? FindOnOrAfter(
        ReminderSchedule schedule,
        DateTimeOffset fromUtc)
    {
        return Find(schedule, fromUtc, true);
    }

    public static DateTimeOffset? FindAfter(
        ReminderSchedule schedule,
        DateTimeOffset afterUtc)
    {
        return Find(schedule, afterUtc, false);
    }

    private static DateTimeOffset? Find(
        ReminderSchedule schedule,
        DateTimeOffset boundaryUtc,
        bool includeBoundary)
    {
        ArgumentNullException.ThrowIfNull(schedule);

        var zone = schedule.ValidateAndGetTimeZone();

        var offsets = GetOffsets(zone);
        DateTimeOffset? best = null;

        foreach (var date in GetScheduledDates(schedule, boundaryUtc))
        {
            // После следующего локального дня уже нельзя получить более ранний момент UTC.
            if (best.HasValue && date.DayNumber > DateOnly.FromDateTime(best.Value.UtcDateTime).DayNumber + 1)
                break;

            var candidate = ResolveUtcTime(date.ToDateTime(schedule.LocalTime), zone, offsets);
            if (!candidate.HasValue || !MatchesBoundary(candidate.Value, boundaryUtc, includeBoundary))
                continue;

            if (!best.HasValue || candidate.Value < best.Value)
                best = candidate;
        }

        return best;
    }

    private static bool MatchesBoundary(DateTimeOffset candidate, DateTimeOffset boundaryUtc, bool includeBoundary)
    {
        return includeBoundary ? candidate >= boundaryUtc : candidate > boundaryUtc;
    }

    private static IEnumerable<DateOnly> GetScheduledDates(ReminderSchedule schedule, DateTimeOffset boundaryUtc)
    {
        var start = schedule.StartLocalDate;
        var end = schedule.EndLocalDate ?? DateOnly.MaxValue;
        var utcDay = DateOnly.FromDateTime(boundaryUtc.UtcDateTime).DayNumber;

        // Из-за смещения часового пояса локальная дата может
        // приходиться на предыдущий день относительно даты в UTC.
        var earliestDate = DateOnly.FromDayNumber(
            Math.Max(start.DayNumber, utcDay - 1));

        if (earliestDate > end)
            yield break;

        var interval = (long)(schedule.RepeatInterval ?? 1);

        if (schedule.RepeatUnit == RepeatUnit.Week)
            interval *= 7;

        var firstIndex = Distance(start, earliestDate, schedule.RepeatUnit) / interval;
        var lastIndex = Distance(start, end, schedule.RepeatUnit) / interval;

        for (var index = firstIndex; index <= lastIndex; index++)
        {
            var date = GetDate(start, schedule.RepeatUnit, (int)(index * interval));

            if (date > end)
                yield break;

            yield return date;
        }
    }

    private static int Distance(DateOnly start, DateOnly end, RepeatUnit unit)
    {
        return unit switch
        {
            RepeatUnit.Day or RepeatUnit.Week => end.DayNumber - start.DayNumber,
            RepeatUnit.Month => (end.Year - start.Year) * 12 + end.Month - start.Month,
            RepeatUnit.Year => end.Year - start.Year,
            _ => 0
        };
    }

    private static DateOnly GetDate(DateOnly start, RepeatUnit unit, int distance)
    {
        return unit switch
        {
            RepeatUnit.Day or RepeatUnit.Week => start.AddDays(distance),
            RepeatUnit.Month => start.AddMonths(distance),
            RepeatUnit.Year => start.AddYears(distance),
            _ => start
        };
    }

    private static HashSet<TimeSpan> GetOffsets(TimeZoneInfo zone)
    {
        var offsets = new HashSet<TimeSpan> { zone.BaseUtcOffset };

        foreach (var rule in zone.GetAdjustmentRules())
        {
            var standard = zone.BaseUtcOffset + rule.BaseUtcOffsetDelta;
            offsets.Add(standard);
            offsets.Add(standard + rule.DaylightDelta);
        }

        return offsets;
    }

    private static DateTimeOffset? ResolveUtcTime(
        DateTime localTime,
        TimeZoneInfo zone,
        HashSet<TimeSpan> offsets)
    {
        DateTimeOffset? shifted = null;
        DateTimeOffset? firstExactMatch = null;

        foreach (var offset in offsets)
        {
            var candidate = ToUtc(localTime, offset);

            if (!candidate.HasValue)
                continue;

            var actualOffset = zone.GetUtcOffset(candidate.Value);

            if (actualOffset == offset)
            {
                if (!firstExactMatch.HasValue || candidate.Value < firstExactMatch.Value)
                    firstExactMatch = candidate;
            }
            else if (IsForwardGap(localTime, zone, offset, actualOffset))
            {
                if (!shifted.HasValue || candidate.Value < shifted.Value)
                    shifted = candidate;
            }
        }

        // При повторе местного времени выбираем первое наступление до проверки границы поиска.
        return firstExactMatch ?? shifted;
    }

    private static bool IsForwardGap(DateTime localTime, TimeZoneInfo zone, TimeSpan offset, TimeSpan actualOffset)
    {
        if (actualOffset <= offset)
            return false;

        // При пропуске местного времени старое смещение даёт момент после перевода часов,
        // а новое смещение возвращает нас к моменту до перевода.
        var beforeTransition = ToUtc(localTime, actualOffset);
        return beforeTransition.HasValue && zone.GetUtcOffset(beforeTransition.Value) == offset;
    }

    private static DateTimeOffset? ToUtc(DateTime localTime, TimeSpan offset)
    {
        var ticks = localTime.Ticks - offset.Ticks;

        return ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks
            ? new DateTimeOffset(ticks, TimeSpan.Zero)
            : null;
    }
}

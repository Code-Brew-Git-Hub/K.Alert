using FluentAssertions;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Scheduling;

namespace ReminderService.UnitTests.DomainTests.SchedulingTests;

[TestFixture]
public class ScheduleCalculatorTests
{
    [Test]
    public void FindOnOrAfter_AtOccurrence_ReturnsSameInstant()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2026, 11, 15), new TimeOnly(9, 0),
            "Asia/Yekaterinburg", RepeatUnit.None, null, null);
        var occurrence = Utc(2026, 11, 15, 4);

        ScheduleCalculator.FindOnOrAfter(schedule, occurrence)
            .Should().Be(occurrence);
        ScheduleCalculator.FindAfter(schedule, occurrence)
            .Should().BeNull();
    }

    [Test]
    public void MonthlySchedule_ReturnsToOriginalDayAfterShortMonth()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2025, 1, 31), new TimeOnly(9, 0),
            "UTC", RepeatUnit.Month, 1, new DateOnly(2025, 4, 30));

        var january = Utc(2025, 1, 31, 9);
        var february = Utc(2025, 2, 28, 9);
        var march = Utc(2025, 3, 31, 9);
        var april = Utc(2025, 4, 30, 9);

        ScheduleCalculator.FindAfter(schedule, january).Should().Be(february);
        ScheduleCalculator.FindAfter(schedule, february).Should().Be(march);
        ScheduleCalculator.FindAfter(schedule, march).Should().Be(april);
        ScheduleCalculator.FindAfter(schedule, april).Should().BeNull();
    }

    [Test]
    public void YearlySchedule_UsesFebruary28AndReturnsToLeapDay()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2024, 2, 29), new TimeOnly(9, 0),
            "UTC", RepeatUnit.Year, 1, null);

        ScheduleCalculator.FindAfter(schedule, Utc(2024, 2, 29, 9))
            .Should().Be(Utc(2025, 2, 28, 9));
        ScheduleCalculator.FindAfter(schedule, Utc(2027, 2, 28, 9))
            .Should().Be(Utc(2028, 2, 29, 9));
    }

    [Test]
    public void WeeklySchedule_RespectsRepeatInterval()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2026, 11, 2), new TimeOnly(9, 0),
            "UTC", RepeatUnit.Week, 2, null);

        ScheduleCalculator.FindAfter(schedule, Utc(2026, 11, 2, 9))
            .Should().Be(Utc(2026, 11, 16, 9));
        ScheduleCalculator.FindOnOrAfter(schedule, Utc(2026, 11, 17, 9))
            .Should().Be(Utc(2026, 11, 30, 9));
    }

    [Test]
    public void FindOnOrAfter_AfterPause_SkipsEarlierOccurrences()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2026, 11, 13), new TimeOnly(9, 0),
            "UTC", RepeatUnit.Day, 1, null);
        var resumedAt = Utc(2026, 11, 15, 10);

        ScheduleCalculator.FindOnOrAfter(schedule, resumedAt)
            .Should().Be(Utc(2026, 11, 16, 9));
    }

    [Test]
    public void FindAfter_FromLastScheduledOccurrence_ReturnsMissedDatesInOrder()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2026, 11, 13), new TimeOnly(9, 0),
            "UTC", RepeatUnit.Day, 1, new DateOnly(2026, 11, 15));
        var thirteenth = Utc(2026, 11, 13, 9);
        var fourteenth = Utc(2026, 11, 14, 9);
        var fifteenth = Utc(2026, 11, 15, 9);

        ScheduleCalculator.FindAfter(schedule, thirteenth).Should().Be(fourteenth);
        ScheduleCalculator.FindAfter(schedule, fourteenth).Should().Be(fifteenth);
        ScheduleCalculator.FindAfter(schedule, fifteenth).Should().BeNull();
    }

    [Test]
    public void SpringForward_ShiftsOccurrenceByGap_ThenRestoresLocalTime()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2025, 3, 30), new TimeOnly(2, 30),
            "Europe/Berlin", RepeatUnit.Day, 1, null);

        // 02:30 пропущено. Срабатывание переносится на 03:30 по Берлину.
        var shifted = Utc(2025, 3, 30, 1, 30);

        ScheduleCalculator.FindOnOrAfter(schedule, Utc(2025, 3, 30, 0))
            .Should().Be(shifted);

        // На следующий день срабатывание снова в 02:30 по Берлину.
        ScheduleCalculator.FindAfter(schedule, shifted)
            .Should().Be(Utc(2025, 3, 31, 0, 30));
    }

    [Test]
    public void SpringForward_HalfHourGap_ShiftsOccurrenceByThirtyMinutes()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2025, 10, 5), new TimeOnly(2, 15),
            "Australia/Lord_Howe", RepeatUnit.None, null, null);

        // 02:15 переносится на 02:45 по местному времени.
        ScheduleCalculator.FindOnOrAfter(schedule, Utc(2025, 10, 4, 0))
            .Should().Be(Utc(2025, 10, 4, 15, 45));
    }

    [Test]
    public void FallBack_OneTimeSchedule_ReturnsOnlyFirstUtcInstant()
    {
        var date = new DateOnly(2025, 10, 26);
        var schedule = new ReminderSchedule(
            date, new TimeOnly(2, 30),
            "Europe/Berlin", RepeatUnit.None, null, date);
        var first = Utc(2025, 10, 26, 0, 30);

        ScheduleCalculator.FindOnOrAfter(schedule, first).Should().Be(first);
        ScheduleCalculator.FindAfter(schedule, first).Should().BeNull();
        ScheduleCalculator.FindOnOrAfter(schedule, first.AddMinutes(15))
            .Should().BeNull();
    }

    [Test]
    public void FallBack_DailySchedule_SkipsSecondInstantEvenWhenSearchingBetweenThem()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2025, 10, 26), new TimeOnly(2, 30),
            "Europe/Berlin", RepeatUnit.Day, 1, null);
        var first = Utc(2025, 10, 26, 0, 30);
        var nextDay = Utc(2025, 10, 27, 1, 30);

        ScheduleCalculator.FindAfter(schedule, first).Should().Be(nextDay);
        ScheduleCalculator.FindOnOrAfter(schedule, first.AddMinutes(15))
            .Should().Be(nextDay);
    }

    [Test]
    public void EndLocalDate_IncludesOccurrenceShiftedIntoNextLocalDay()
    {
        var date = new DateOnly(2011, 12, 30);
        var schedule = new ReminderSchedule(
            date, new TimeOnly(14, 0),
            "Pacific/Apia", RepeatUnit.None, null, date);

        // В Апиа пропустили 30 декабря. Срабатывание переносится
        // на 31 декабря, 14:00 по местному времени.
        ScheduleCalculator.FindOnOrAfter(schedule, Utc(2011, 12, 30, 12))
            .Should().Be(Utc(2011, 12, 31, 0));
    }

    [Test]
    public void SkippedLocalDay_ReturnsEachDistinctUtcInstantOnce()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2011, 12, 30),
            new TimeOnly(14, 0),
            "Pacific/Apia",
            RepeatUnit.Day,
            1,
            new DateOnly(2011, 12, 31));

        var zone = TimeZoneInfo.FindSystemTimeZoneById(schedule.TimeZoneId);
        var firstUtc = Utc(2011, 12, 31, 0);
        var firstLocal = TimeZoneInfo.ConvertTimeFromUtc(firstUtc.UtcDateTime, zone);

        ScheduleCalculator.FindOnOrAfter(schedule, Utc(2011, 12, 30, 12))
            .Should().Be(firstUtc);

        var next = ScheduleCalculator.FindAfter(schedule, firstUtc);

        switch (firstLocal)
        {
            case var local when local == new DateTime(2011, 12, 31, 14, 0, 0):
                // Пропущено 30 декабря. Обе даты дают один UTC-момент.
                next.Should().BeNull();
                break;

            case var local when local == new DateTime(2011, 12, 30, 14, 0, 0):
                // Пропущено 31 декабря. Сдвинутое срабатывание даёт второй момент.
                var secondUtc = Utc(2012, 1, 1, 0);
                next.Should().Be(secondUtc);
                ScheduleCalculator.FindAfter(schedule, secondUtc).Should().BeNull();
                break;

            default:
                Assert.Fail($"Неожиданное локальное время для Pacific/Apia: {firstLocal:O}");
                break;
        }
    }

    [Test]
    public void Search_BoundaryWithOffset_UsesUtcDate()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2026, 11, 5), new TimeOnly(23, 0),
            "Etc/GMT+12", RepeatUnit.None, null, null);

        var occurrence = Utc(2026, 11, 6, 11);
        var boundary = occurrence.ToOffset(TimeSpan.FromHours(14));

        ScheduleCalculator.FindOnOrAfter(schedule, boundary)
            .Should().Be(occurrence);
        ScheduleCalculator.FindAfter(schedule, boundary)
            .Should().BeNull();
    }

    [TestCase(RepeatUnit.Day, 1, 2025, 3, 29, 2025, 3, 30, 7)]
    [TestCase(RepeatUnit.Week, 1, 2025, 3, 23, 2025, 3, 30, 7)]
    [TestCase(RepeatUnit.Day, 1, 2025, 10, 25, 2025, 10, 26, 8)]
    [TestCase(RepeatUnit.Week, 1, 2025, 10, 19, 2025, 10, 26, 8)]
    public void RepeatingSchedule_AcrossClockChange_PreservesLocalTime(
        RepeatUnit unit,
        int interval,
        int startYear,
        int startMonth,
        int startDay,
        int nextYear,
        int nextMonth,
        int nextDay,
        int nextUtcHour)
    {
        var start = new DateOnly(startYear, startMonth, startDay);
        var schedule = new ReminderSchedule(
            start, new TimeOnly(9, 0), "Europe/Berlin", unit, interval, null);
        var firstUtcHour = startMonth == 3 ? 8 : 7;

        ScheduleCalculator.FindAfter(schedule, Utc(startYear, startMonth, startDay, firstUtcHour))
            .Should().Be(Utc(nextYear, nextMonth, nextDay, nextUtcHour));
    }

    [Test]
    public void MonthlySchedule_SeveralMonthsInterval_PreservesOriginalDay()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2025, 7, 31), new TimeOnly(9, 0),
            "UTC", RepeatUnit.Month, 2, null);

        ScheduleCalculator.FindAfter(schedule, Utc(2025, 7, 31, 9))
            .Should().Be(Utc(2025, 9, 30, 9));
        ScheduleCalculator.FindAfter(schedule, Utc(2025, 9, 30, 9))
            .Should().Be(Utc(2025, 11, 30, 9));
        ScheduleCalculator.FindAfter(schedule, Utc(2025, 11, 30, 9))
            .Should().Be(Utc(2026, 1, 31, 9));
    }

    [Test]
    public void YearlySchedule_SeveralYearsInterval_PreservesOriginalLeapDay()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2024, 2, 29), new TimeOnly(9, 0),
            "UTC", RepeatUnit.Year, 2, null);

        ScheduleCalculator.FindAfter(schedule, Utc(2024, 2, 29, 9))
            .Should().Be(Utc(2026, 2, 28, 9));
        ScheduleCalculator.FindAfter(schedule, Utc(2026, 2, 28, 9))
            .Should().Be(Utc(2028, 2, 29, 9));
    }

    [TestCase(RepeatUnit.None)]
    [TestCase(RepeatUnit.Day)]
    [TestCase(RepeatUnit.Week)]
    [TestCase(RepeatUnit.Month)]
    [TestCase(RepeatUnit.Year)]
    public void Search_BeforeStart_ReturnsFirstOccurrence(RepeatUnit unit)
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2026, 11, 15), new TimeOnly(9, 0),
            "Asia/Yekaterinburg", unit, unit == RepeatUnit.None ? null : 1, null);
        var first = Utc(2026, 11, 15, 4);

        ScheduleCalculator.FindOnOrAfter(schedule, first.AddYears(-1)).Should().Be(first);
        ScheduleCalculator.FindAfter(schedule, first.AddYears(-1)).Should().Be(first);
    }

    [TestCase("Pacific/Kiritimati", 2026, 11, 14, 19)]
    [TestCase("Etc/GMT+12", 2026, 11, 15, 21)]
    public void EndLocalDate_IsInclusiveInScheduleTimeZone(
        string timeZoneId,
        int year,
        int month,
        int day,
        int hour)
    {
        var end = new DateOnly(2026, 11, 15);
        var schedule = new ReminderSchedule(
            end.AddDays(-1), new TimeOnly(9, 0), timeZoneId, RepeatUnit.Day, 1, end);
        var last = Utc(year, month, day, hour);

        ScheduleCalculator.FindAfter(schedule, last.AddDays(-1)).Should().Be(last);
        ScheduleCalculator.FindOnOrAfter(schedule, last).Should().Be(last);
        ScheduleCalculator.FindAfter(schedule, last).Should().BeNull();
    }

    [Test]
    public void FallBack_HalfHourChange_ReturnsOnlyFirstOccurrence()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2025, 4, 6), new TimeOnly(1, 45),
            "Australia/Lord_Howe", RepeatUnit.Day, 1, null);
        var first = Utc(2025, 4, 5, 14, 45);
        var nextDay = Utc(2025, 4, 6, 15, 15);

        ScheduleCalculator.FindOnOrAfter(schedule, first).Should().Be(first);
        ScheduleCalculator.FindAfter(schedule, first).Should().Be(nextDay);
        ScheduleCalculator.FindOnOrAfter(schedule, first.AddMinutes(15)).Should().Be(nextDay);
    }

    [Test]
    public void SpringForward_WeeklySchedule_RestoresOriginalLocalTime()
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2025, 3, 23), new TimeOnly(2, 30),
            "Europe/Berlin", RepeatUnit.Week, 1, null);
        var shifted = Utc(2025, 3, 30, 1, 30);

        ScheduleCalculator.FindAfter(schedule, Utc(2025, 3, 23, 1, 30))
            .Should().Be(shifted);
        ScheduleCalculator.FindAfter(schedule, shifted)
            .Should().Be(Utc(2025, 4, 6, 0, 30));
    }

    [TestCase(RepeatUnit.Day)]
    [TestCase(RepeatUnit.Week)]
    [TestCase(RepeatUnit.Month)]
    [TestCase(RepeatUnit.Year)]
    public void Search_MaximumInterval_DoesNotOverflow(RepeatUnit unit)
    {
        var schedule = new ReminderSchedule(
            new DateOnly(2026, 11, 15), new TimeOnly(9, 0),
            "UTC", unit, int.MaxValue, null);

        ScheduleCalculator.FindOnOrAfter(schedule, Utc(2026, 11, 15, 9))
            .Should().Be(Utc(2026, 11, 15, 9));
        ScheduleCalculator.FindAfter(schedule, Utc(2026, 11, 15, 9))
            .Should().BeNull();
    }

    [TestCase(RepeatUnit.Day)]
    [TestCase(RepeatUnit.Week)]
    [TestCase(RepeatUnit.Month)]
    [TestCase(RepeatUnit.Year)]
    public void Search_AtLastRepresentableDate_ReturnsNullAfterLastOccurrence(RepeatUnit unit)
    {
        var schedule = new ReminderSchedule(
            DateOnly.MaxValue, new TimeOnly(9, 0), "UTC", unit, 1, null);
        var last = Utc(9999, 12, 31, 9);

        ScheduleCalculator.FindOnOrAfter(schedule, last).Should().Be(last);
        ScheduleCalculator.FindAfter(schedule, last).Should().BeNull();
    }

    private static DateTimeOffset Utc(int year, int month, int day, int hour, int minute = 0)
    {
        return new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero);
    }
}

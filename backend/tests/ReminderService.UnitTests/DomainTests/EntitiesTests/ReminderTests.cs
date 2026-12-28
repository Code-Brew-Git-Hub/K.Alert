using FluentAssertions;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;
using ReminderService.Domain.Scheduling;

namespace ReminderService.UnitTests.DomainTests.EntitiesTests;

[TestFixture]
public class ReminderTests
{
    private static readonly Guid ReminderId = Guid.NewGuid();
    private static readonly Guid TeamId = Guid.NewGuid();
    private static readonly Guid AuthorId = Guid.NewGuid();

    private static readonly DateTimeOffset CreatedAt =
        new(2026, 11, 5, 10, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset FirstOccurrenceAt =
        CreatedAt.AddHours(1);

    private static readonly DateOnly StartDate = new(2026, 11, 5);
    private static readonly TimeOnly LocalTime = new(16, 0);

    private const string TimeZoneId = "Asia/Yekaterinburg";

    [Test]
    public void Constructor_NullSchedule_Throws()
    {
        Action create = () => new Reminder(ReminderId, TeamId, "Название", "Текст", null!, AuthorId, CreatedAt);

        create.Should().Throw<ArgumentNullException>().WithParameterName("schedule");
    }

    [Test]
    public void ChangeSchedule_NullSchedule_ThrowsAndPreservesState()
    {
        var reminder = Create();
        var before = Snapshot(reminder);

        var change = () => reminder.ChangeSchedule(null!, CreatedAt);

        change.Should().Throw<ArgumentNullException>().WithParameterName("schedule");
        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [Test]
    public void Constructor_ValidArguments_CreatesActiveReminder()
    {
        var reminder = Create();

        reminder.Should().BeEquivalentTo(new
        {
            Id = ReminderId,
            TeamId,
            Title = "Напоминание",
            Text = "Текст сообщения",
            StartLocalDate = StartDate,
            LocalTime,
            TimeZoneId,
            RepeatUnit = RepeatUnit.None,
            RepeatInterval = (int?)null,
            EndLocalDate = (DateOnly?)null,
            NextOccurrenceAt = (DateTimeOffset?)FirstOccurrenceAt,
            Status = ReminderStatus.Active,
            CreatedByUserId = AuthorId,
            CreatedAt,
            UpdatedAt = CreatedAt,
            Version = 1L
        });
    }

    [TestCase("id", TestName = "Constructor_EmptyId_Throws")]
    [TestCase("teamId", TestName = "Constructor_EmptyTeamId_Throws")]
    [TestCase(
        "createdByUserId",
        TestName = "Constructor_EmptyCreatedByUserId_Throws")]
    public void Constructor_EmptyIdentifier_Throws(string parameterName)
    {
        Action action = () => Create(
            parameterName == "id" ? Guid.Empty : ReminderId,
            parameterName == "teamId" ? Guid.Empty : TeamId,
            createdByUserId: parameterName == "createdByUserId"
                ? Guid.Empty
                : AuthorId);

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName(parameterName);
    }

    [TestCase(null, "title", TestName = "Constructor_NullTitle_Throws")]
    [TestCase("", "title", TestName = "Constructor_EmptyTitle_Throws")]
    [TestCase("   ", "title", TestName = "Constructor_WhitespaceTitle_Throws")]
    [TestCase(null, "text", TestName = "Constructor_NullText_Throws")]
    [TestCase("", "text", TestName = "Constructor_EmptyText_Throws")]
    [TestCase("   ", "text", TestName = "Constructor_WhitespaceText_Throws")]
    public void Constructor_InvalidContent_Throws(
        string? value,
        string parameterName)
    {
        Action action = () => Create(
            title: parameterName == "title" ? value! : "Название",
            text: parameterName == "text" ? value! : "Текст");

        action.Should()
            .Throw<DomainValidationException>().Which.Error.Should().Be(parameterName == "title"
                ? DomainValidationError.InvalidTitle
                : DomainValidationError.InvalidText);
    }

    [Test]
    public void Constructor_TrimsTitleAndPreservesTextFormatting()
    {
        var reminder = Create(
            title: "  Напоминание  ",
            text: "  Первая строка\nВторая строка  ");

        reminder.Title.Should().Be("Напоминание");
        reminder.Text.Should().Be("  Первая строка\nВторая строка  ");
    }

    [TestCase(null, TestName = "Constructor_NullTimeZoneId_Throws")]
    [TestCase("", TestName = "Constructor_EmptyTimeZoneId_Throws")]
    [TestCase("   ", TestName = "Constructor_WhitespaceTimeZoneId_Throws")]
    [TestCase("Invalid/TimeZone", TestName = "Constructor_UnknownTimeZoneId_Throws")]
    [TestCase("Eastern Standard Time", TestName = "Constructor_WindowsTimeZoneId_Throws")]
    public void Constructor_InvalidTimeZoneId_Throws(string? timeZoneId)
    {
        Action action = () => Create(timeZoneId: timeZoneId!);

        action.Should()
            .Throw<DomainValidationException>().Which.Error.Should().Be(DomainValidationError.InvalidTimeZoneId);
    }

    [Test]
    public void Constructor_UnknownRepeatUnit_Throws()
    {
        Action action = () => Create(repeatUnit: (RepeatUnit)999);

        action.Should()
            .Throw<DomainValidationException>().Which.Error.Should().Be(DomainValidationError.InvalidRepeatUnit);
    }

    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(1)]
    public void Constructor_OneTimeReminderWithInterval_Throws(int interval)
    {
        Action action = () => Create(
            repeatUnit: RepeatUnit.None,
            repeatInterval: interval);

        action.Should()
            .Throw<DomainValidationException>().Which.Error.Should().Be(DomainValidationError.InvalidRepeatInterval);
    }

    [Test]
    public void Constructor_RepeatingReminderWithoutPositiveInterval_Throws()
    {
        foreach (RepeatUnit unit in Enum.GetValues(typeof(RepeatUnit)))
        {
            if (unit == RepeatUnit.None)
                continue;

            foreach (var interval in new int?[] { null, -1, 0 })
            {
                Action action = () => Create(
                    repeatUnit: unit,
                    repeatInterval: interval);

                action.Should()
                    .Throw<DomainValidationException>(
                        $"единица повторения: {unit}, интервал: {interval}").Which.Error.Should()
                    .Be(DomainValidationError.InvalidRepeatInterval);
            }
        }
    }

    [Test]
    public void Constructor_RepeatingReminderWithPositiveInterval_Succeeds()
    {
        foreach (RepeatUnit unit in Enum.GetValues(typeof(RepeatUnit)))
        {
            if (unit == RepeatUnit.None)
                continue;

            var reminder = Create(repeatUnit: unit, repeatInterval: 2);

            reminder.RepeatUnit.Should().Be(unit);
            reminder.RepeatInterval.Should().Be(2);
        }
    }

    [Test]
    public void Constructor_EndDateBeforeStartDate_Throws()
    {
        Action action = () => Create(
            endLocalDate: StartDate.AddDays(-1));

        action.Should()
            .Throw<DomainValidationException>().Which.Error.Should().Be(DomainValidationError.InvalidEndLocalDate);
    }

    [Test]
    public void Constructor_EndDateEqualsStartDate_Succeeds()
    {
        var reminder = Create(endLocalDate: StartDate);

        reminder.EndLocalDate.Should().Be(StartDate);
    }

    [Test]
    public void UpdateContent_ValidArguments_UpdatesContentAndVersion()
    {
        var reminder = Create();
        var updatedAt = CreatedAt.AddMinutes(1);

        reminder.UpdateContent("  Новое название  ", "  Новый текст\n", updatedAt);

        reminder.Title.Should().Be("Новое название");
        reminder.Text.Should().Be("  Новый текст\n");
        reminder.UpdatedAt.Should().Be(updatedAt);
        reminder.Version.Should().Be(2);
        reminder.NextOccurrenceAt.Should().Be(FirstOccurrenceAt);
        reminder.Status.Should().Be(ReminderStatus.Active);
    }

    [TestCase(null, "title")]
    [TestCase("", "title")]
    [TestCase("   ", "title")]
    [TestCase(null, "text")]
    [TestCase("", "text")]
    [TestCase("   ", "text")]
    public void UpdateContent_InvalidContent_DoesNotChangeState(
        string? value,
        string parameterName)
    {
        var reminder = Create();
        var before = Snapshot(reminder);

        var action = () => reminder.UpdateContent(
            parameterName == "title" ? value! : "Новое название",
            parameterName == "text" ? value! : "Новый текст",
            CreatedAt.AddMinutes(1));

        action.Should()
            .Throw<DomainValidationException>().Which.Error.Should().Be(parameterName == "title"
                ? DomainValidationError.InvalidTitle
                : DomainValidationError.InvalidText);

        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [Test]
    public void ChangeSchedule_ActiveReminder_UpdatesScheduleAndVersion()
    {
        var reminder = Create();
        var newStartDate = StartDate.AddDays(1);
        var newTime = new TimeOnly(18, 30);
        var nextOccurrenceAt = new DateTimeOffset(
            newStartDate.ToDateTime(newTime),
            TimeSpan.Zero);
        var updatedAt = CreatedAt.AddMinutes(1);

        reminder.ChangeSchedule(new ReminderSchedule(newStartDate, newTime, "UTC", RepeatUnit.None, null, newStartDate),
            updatedAt);

        reminder.StartLocalDate.Should().Be(newStartDate);
        reminder.LocalTime.Should().Be(newTime);
        reminder.TimeZoneId.Should().Be("UTC");
        reminder.RepeatUnit.Should().Be(RepeatUnit.None);
        reminder.RepeatInterval.Should().BeNull();
        reminder.EndLocalDate.Should().Be(newStartDate);
        reminder.NextOccurrenceAt.Should().Be(nextOccurrenceAt);
        reminder.Status.Should().Be(ReminderStatus.Active);
        reminder.UpdatedAt.Should().Be(updatedAt);
        reminder.Version.Should().Be(2);
    }

    [Test]
    public void ChangeSchedule_PausedReminder_KeepsPausedState()
    {
        var reminder = Create();
        reminder.Pause(CreatedAt.AddMinutes(1));

        var updatedAt = CreatedAt.AddMinutes(2);

        ChangeSchedule(reminder, updatedAt);

        reminder.Status.Should().Be(ReminderStatus.Paused);
        reminder.NextOccurrenceAt.Should().BeNull();
        reminder.UpdatedAt.Should().Be(updatedAt);
        reminder.Version.Should().Be(3);
    }

    [Test]
    public void ChangeSchedule_ActiveWithoutFutureOccurrence_DoesNotChangeState()
    {
        var reminder = Create();
        var before = Snapshot(reminder);

        var action = () =>
            reminder.ChangeSchedule(
                new ReminderSchedule(StartDate.AddDays(-1), LocalTime, TimeZoneId, RepeatUnit.None, null, null),
                FirstOccurrenceAt.AddTicks(1));

        action.Should().Throw<DomainValidationException>().Which.Error.Should()
            .Be(DomainValidationError.InvalidStartLocalDate);
        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [Test]
    public void ChangeSchedule_InvalidSchedule_DoesNotChangeState()
    {
        var reminder = Create();
        var before = Snapshot(reminder);

        var action = () =>
            reminder.ChangeSchedule(new ReminderSchedule(StartDate, LocalTime, TimeZoneId, RepeatUnit.None, 1, null),
                CreatedAt.AddMinutes(1));

        action.Should()
            .Throw<DomainValidationException>().Which.Error.Should().Be(DomainValidationError.InvalidRepeatInterval);

        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [Test]
    public void Pause_ActiveReminder_ClearsNextOccurrenceAndUpdatesVersion()
    {
        var reminder = Create();
        var updatedAt = CreatedAt.AddMinutes(1);

        reminder.Pause(updatedAt);

        reminder.Status.Should().Be(ReminderStatus.Paused);
        reminder.NextOccurrenceAt.Should().BeNull();
        reminder.UpdatedAt.Should().Be(updatedAt);
        reminder.Version.Should().Be(2);
    }

    [Test]
    public void Pause_AlreadyPaused_DoesNotChangeState()
    {
        var reminder = Create();
        reminder.Pause(CreatedAt.AddMinutes(1));
        var before = Snapshot(reminder);

        reminder.Pause(CreatedAt.AddMinutes(2));

        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [Test]
    public void Resume_PausedReminder_ActivatesAndUpdatesVersion()
    {
        var reminder = Create();
        reminder.Pause(CreatedAt.AddMinutes(1));

        var updatedAt = CreatedAt.AddMinutes(2);

        reminder.Resume(updatedAt);

        reminder.Status.Should().Be(ReminderStatus.Active);
        reminder.NextOccurrenceAt.Should().Be(FirstOccurrenceAt);
        reminder.UpdatedAt.Should().Be(updatedAt);
        reminder.Version.Should().Be(3);
    }

    [Test]
    public void Resume_PausedReminderWithoutNextOccurrence_ThrowsAndPreservesState()
    {
        var reminder = Create();
        reminder.Pause(CreatedAt.AddMinutes(1));
        var before = Snapshot(reminder);
        var updatedAt = FirstOccurrenceAt.AddDays(1);

        var action = () => reminder.Resume(updatedAt);

        action.Should().Throw<DomainRuleException>()
            .Which.Error.Should().Be(DomainError.NoFutureOccurrences);
        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [Test]
    public void AdvanceSchedule_OverdueReminder_KeepsNextMissedOccurrence()
    {
        var reminder = CreateRepeating();
        var nextOccurrenceAt = FirstOccurrenceAt.AddDays(1);
        var updatedAt = FirstOccurrenceAt.AddDays(3);

        reminder.AdvanceSchedule(updatedAt);

        reminder.Status.Should().Be(ReminderStatus.Active);
        reminder.NextOccurrenceAt.Should().Be(nextOccurrenceAt);
        reminder.UpdatedAt.Should().Be(updatedAt);
        reminder.Version.Should().Be(2);
    }

    [TestCase(false, TestName = "AdvanceSchedule_OneTimeWithoutNext_Completes")]
    [TestCase(true, TestName = "AdvanceSchedule_RepeatingWithoutNext_Completes")]
    public void AdvanceSchedule_WithoutNextOccurrence_CompletesReminder(
        bool repeating)
    {
        var reminder = repeating ? CreateRepeating(StartDate) : Create();

        reminder.AdvanceSchedule(FirstOccurrenceAt);

        reminder.Status.Should().Be(ReminderStatus.Completed);
        reminder.NextOccurrenceAt.Should().BeNull();
        reminder.UpdatedAt.Should().Be(FirstOccurrenceAt);
        reminder.Version.Should().Be(2);
    }

    [Test]
    public void AdvanceSchedule_BeforeCurrentOccurrence_DoesNotChangeState()
    {
        var reminder = CreateRepeating();
        var before = Snapshot(reminder);

        var action = () => reminder.AdvanceSchedule(FirstOccurrenceAt.AddTicks(-1));

        action.Should().Throw<DomainRuleException>()
            .Which.Error.Should().Be(DomainError.InvalidReminderState);
        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [TestCase("Invalid/TimeZone")]
    [TestCase("Eastern Standard Time")]
    public void ChangeSchedule_PausedReminderWithInvalidTimeZone_DoesNotChangeState(string timeZoneId)
    {
        var reminder = Create();
        reminder.Pause(CreatedAt);
        var before = Snapshot(reminder);

        var action = () =>
            reminder.ChangeSchedule(new ReminderSchedule(StartDate, LocalTime, timeZoneId, RepeatUnit.None, null, null),
                CreatedAt);

        action.Should().Throw<DomainValidationException>().Which.Error.Should()
            .Be(DomainValidationError.InvalidTimeZoneId);
        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [Test]
    public void AdvanceSchedule_OneTimeAtFallBack_CompletesAfterFirstOccurrence()
    {
        var first = new DateTimeOffset(2026, 11, 1, 5, 30, 0, TimeSpan.Zero);
        var reminder = new Reminder(ReminderId, TeamId, "Название", "Текст",
            new ReminderSchedule(new DateOnly(2026, 11, 1), new TimeOnly(1, 30), "America/New_York", RepeatUnit.None,
                null, null), AuthorId, first.AddDays(-1));

        reminder.AdvanceSchedule(first);

        reminder.Status.Should().Be(ReminderStatus.Completed);
        reminder.NextOccurrenceAt.Should().BeNull();
        reminder.Version.Should().Be(2);
    }

    [TestCase(ReminderStatus.Active)]
    [TestCase(ReminderStatus.Paused)]
    [TestCase(ReminderStatus.Completed)]
    public void Delete_Reminder_DeletesAndUpdatesVersion(ReminderStatus status)
    {
        var reminder = CreateInStatus(status);
        var previousVersion = reminder.Version;
        var updatedAt = CreatedAt.AddDays(1);

        reminder.Delete(updatedAt);

        reminder.Status.Should().Be(ReminderStatus.Deleted);
        reminder.NextOccurrenceAt.Should().BeNull();
        reminder.UpdatedAt.Should().Be(updatedAt);
        reminder.Version.Should().Be(previousVersion + 1);
    }

    [Test]
    public void Delete_AlreadyDeleted_DoesNotChangeState()
    {
        var reminder = CreateInStatus(ReminderStatus.Deleted);
        var before = Snapshot(reminder);

        reminder.Delete(CreatedAt.AddDays(1));

        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [TestCase(ReminderStatus.Deleted, "UpdateContent")]
    [TestCase(ReminderStatus.Deleted, "ChangeSchedule")]
    [TestCase(ReminderStatus.Completed, "Pause")]
    [TestCase(ReminderStatus.Deleted, "Pause")]
    [TestCase(ReminderStatus.Completed, "Resume")]
    [TestCase(ReminderStatus.Deleted, "Resume")]
    [TestCase(ReminderStatus.Paused, "AdvanceSchedule")]
    [TestCase(ReminderStatus.Completed, "AdvanceSchedule")]
    [TestCase(ReminderStatus.Deleted, "AdvanceSchedule")]
    public void Operation_InForbiddenStatus_DoesNotChangeState(
        ReminderStatus status,
        string operation)
    {
        var reminder = CreateInStatus(status);
        var before = Snapshot(reminder);

        var action = () => Execute(
            reminder,
            operation,
            CreatedAt.AddDays(1));

        var expectedError = status == ReminderStatus.Deleted
            ? DomainError.ReminderDeleted
            : DomainError.InvalidReminderState;
        action.Should().Throw<DomainRuleException>()
            .Which.Error.Should().Be(expectedError);

        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [TestCase("UpdateContent")]
    [TestCase("ChangeSchedule")]
    [TestCase("Pause")]
    [TestCase("Resume")]
    [TestCase("AdvanceSchedule")]
    [TestCase("Delete")]
    public void Operation_TimeBeforePreviousChange_DoesNotChangeState(
        string operation)
    {
        var reminder = CreateForOperation(operation);
        var before = Snapshot(reminder);
        var invalidTime = reminder.UpdatedAt.AddTicks(-1)
            .ToOffset(TimeSpan.FromHours(5));

        var action = () => Execute(reminder, operation, invalidTime);

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("updatedAt");

        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [TestCase("UpdateContent")]
    [TestCase("ChangeSchedule")]
    [TestCase("Pause")]
    [TestCase("Resume")]
    [TestCase("AdvanceSchedule")]
    [TestCase("Delete")]
    public void Operation_TimeEqualsPreviousChange_Succeeds(string operation)
    {
        var reminder = CreateForOperation(operation);
        var previousVersion = reminder.Version;
        var updatedAt = reminder.UpdatedAt;

        Execute(reminder, operation, updatedAt);

        reminder.UpdatedAt.Should().Be(updatedAt);
        reminder.Version.Should().Be(previousVersion + 1);
    }

    [TestCase(RepeatUnit.None)]
    [TestCase(RepeatUnit.Day)]
    [TestCase(RepeatUnit.Week)]
    [TestCase(RepeatUnit.Month)]
    [TestCase(RepeatUnit.Year)]
    public void Constructor_FirstOccurrenceNotInFuture_Throws(
        RepeatUnit repeatUnit)
    {
        foreach (var createdAt in new[] { FirstOccurrenceAt, FirstOccurrenceAt.AddTicks(1) })
        {
            Action action = () => Create(
                repeatUnit: repeatUnit,
                repeatInterval: repeatUnit == RepeatUnit.None ? null : 1,
                createdAt: createdAt);

            action.Should().Throw<DomainValidationException>(
                    $"первый срок не в будущем при времени создания {createdAt:O}").Which.Error.Should()
                .Be(DomainValidationError.InvalidStartLocalDate);
        }
    }

    [Test]
    public void Constructor_FirstOccurrenceOneTickInFuture_Succeeds()
    {
        var reminder = Create(createdAt: FirstOccurrenceAt.AddTicks(-1));

        reminder.NextOccurrenceAt.Should().Be(FirstOccurrenceAt);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Content_MaximumLengths_PreservesFormatting(bool update)
    {
        var title = string.Concat(Enumerable.Repeat("😀", 100));
        var text = " " + new string('я', 3797) + "\n ";
        var reminder = update ? Create() : Create(title: $"  {title}  ", text: text);

        if (update)
            reminder.UpdateContent($"  {title}  ", text, CreatedAt.AddMinutes(1));

        reminder.Title.Should().Be(title);
        reminder.Title.Length.Should().Be(200);
        reminder.Text.Should().Be(text);
        reminder.Text.Length.Should().Be(3800);
    }

    [TestCase(false, "title")]
    [TestCase(true, "title")]
    [TestCase(false, "text")]
    [TestCase(true, "text")]
    public void Content_ExceedsUtf16Limit_ThrowsAndPreservesState(
        bool update,
        string parameterName)
    {
        var title = parameterName == "title"
            ? string.Concat(Enumerable.Repeat("😀", 100)) + "я"
            : "Название";
        var text = parameterName == "text" ? new string('я', 3801) : "Текст";
        var reminder = Create();
        var before = Snapshot(reminder);

        Action action = update
            ? () => reminder.UpdateContent(title, text, CreatedAt.AddMinutes(1))
            : () => { Create(title: title, text: text); };

        action.Should().Throw<DomainValidationException>().Which.Error.Should().Be(parameterName == "title"
            ? DomainValidationError.InvalidTitle
            : DomainValidationError.InvalidText);
        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [TestCase("\r")]
    [TestCase("\n")]
    [TestCase("\r\n")]
    [TestCase("\u0085")]
    [TestCase("\u2028")]
    [TestCase("\u2029")]
    public void Content_TitleWithLineBreak_ThrowsAndPreservesState(string lineBreak)
    {
        var title = $"Первая{lineBreak}Вторая";
        Action create = () => Create(title: title);
        create.Should().Throw<DomainValidationException>().Which.Error.Should().Be(DomainValidationError.InvalidTitle);

        var reminder = Create();
        var before = Snapshot(reminder);
        var update = () => reminder.UpdateContent(title, "Текст", CreatedAt.AddMinutes(1));

        update.Should().Throw<DomainValidationException>().Which.Error.Should().Be(DomainValidationError.InvalidTitle);
        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [TestCase(ReminderStatus.Active)]
    [TestCase(ReminderStatus.Paused)]
    [TestCase(ReminderStatus.Completed)]
    public void UpdateContent_UnchangedNormalizedValues_DoesNotChangeState(ReminderStatus status)
    {
        var reminder = CreateInStatus(status);
        var before = Snapshot(reminder);

        reminder.UpdateContent($"  {reminder.Title}  ", reminder.Text, CreatedAt.AddDays(1));

        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [TestCase(ReminderStatus.Paused)]
    [TestCase(ReminderStatus.Completed)]
    public void UpdateContent_ChangesContentWithoutChangingScheduleOrStatus(ReminderStatus status)
    {
        var reminder = CreateInStatus(status);
        var version = reminder.Version;
        var next = reminder.NextOccurrenceAt;
        var updatedAt = CreatedAt.AddDays(1);

        reminder.UpdateContent("Другое название", "Другой текст", updatedAt);

        reminder.Title.Should().Be("Другое название");
        reminder.Text.Should().Be("Другой текст");
        reminder.Status.Should().Be(status);
        reminder.NextOccurrenceAt.Should().Be(next);
        reminder.Version.Should().Be(version + 1);
        reminder.UpdatedAt.Should().Be(updatedAt);
    }

    [TestCase(ReminderStatus.Active)]
    [TestCase(ReminderStatus.Paused)]
    [TestCase(ReminderStatus.Completed)]
    public void ChangeSchedule_UnchangedAndPast_DoesNotRecalculate(ReminderStatus status)
    {
        var reminder = CreateInStatus(status);
        var before = Snapshot(reminder);

        reminder.ChangeSchedule(
            new ReminderSchedule(reminder.StartLocalDate, reminder.LocalTime, reminder.TimeZoneId, reminder.RepeatUnit,
                reminder.RepeatInterval, reminder.EndLocalDate), FirstOccurrenceAt.AddDays(2));

        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [Test]
    public void ChangeSchedule_CompletedReminder_ReactivatesWithNewSchedule()
    {
        var reminder = CreateInStatus(ReminderStatus.Completed);
        var updatedAt = CreatedAt.AddDays(1);
        var version = reminder.Version;

        ChangeSchedule(reminder, updatedAt);

        reminder.Status.Should().Be(ReminderStatus.Active);
        reminder.NextOccurrenceAt.Should().Be(
            new DateTimeOffset(2026, 11, 6, 18, 0, 0, TimeSpan.Zero));
        reminder.Version.Should().Be(version + 1);
        reminder.UpdatedAt.Should().Be(updatedAt);
        reminder.Title.Should().Be("Напоминание");
        reminder.Text.Should().Be("Текст сообщения");
        reminder.CreatedByUserId.Should().Be(AuthorId);
    }

    [TestCase(ReminderStatus.Active, false)]
    [TestCase(ReminderStatus.Paused, false)]
    [TestCase(ReminderStatus.Completed, false)]
    [TestCase(ReminderStatus.Active, true)]
    [TestCase(ReminderStatus.Paused, true)]
    [TestCase(ReminderStatus.Completed, true)]
    public void ChangeSchedule_FirstOccurrenceNotInFuture_PreservesState(
        ReminderStatus status,
        bool atBoundary)
    {
        var reminder = CreateInStatus(status);
        var before = Snapshot(reminder);

        // Меняем периодичность: первый срок уже наступил,
        // хотя у нового расписания есть будущие повторы.
        var action = () =>
            reminder.ChangeSchedule(new ReminderSchedule(StartDate, LocalTime, TimeZoneId, RepeatUnit.Day, 1, null),
                atBoundary ? FirstOccurrenceAt : FirstOccurrenceAt.AddDays(1));

        action.Should().Throw<DomainValidationException>().Which.Error.Should()
            .Be(DomainValidationError.InvalidStartLocalDate);
        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [Test]
    public void Resume_AlreadyActive_DoesNotRecalculateOverdueSchedule()
    {
        var reminder = Create();
        var before = Snapshot(reminder);

        reminder.Resume(FirstOccurrenceAt.AddDays(1));

        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [Test]
    public void Resume_AtOneTimeOccurrence_ThrowsAndKeepsPaused()
    {
        var reminder = Create();
        reminder.Pause(CreatedAt);
        var before = Snapshot(reminder);

        var action = () => reminder.Resume(FirstOccurrenceAt);

        action.Should().Throw<DomainRuleException>()
            .Which.Error.Should().Be(DomainError.NoFutureOccurrences);
        Snapshot(reminder).Should().BeEquivalentTo(before);
    }

    [Test]
    public void Resume_RepeatingAtOccurrence_SkipsBoundaryAndPreservesOriginalSequence()
    {
        var reminder = Create(repeatUnit: RepeatUnit.Day, repeatInterval: 2);
        reminder.Pause(CreatedAt);
        var resumedAt = FirstOccurrenceAt.AddDays(4);

        reminder.Resume(resumedAt);

        reminder.NextOccurrenceAt.Should().Be(FirstOccurrenceAt.AddDays(6));
        reminder.StartLocalDate.Should().Be(StartDate);
        reminder.RepeatInterval.Should().Be(2);
        reminder.Status.Should().Be(ReminderStatus.Active);
        reminder.Version.Should().Be(3);
        reminder.UpdatedAt.Should().Be(resumedAt);
    }

    [Test]
    public void AdvanceSchedule_RepeatedAfterOutage_ProcessesEveryMissedOccurrence()
    {
        var reminder = CreateRepeating(StartDate.AddDays(2));
        var now = FirstOccurrenceAt.AddDays(5);

        for (var day = 0; day < 3; day++)
        {
            reminder.NextOccurrenceAt.Should().Be(FirstOccurrenceAt.AddDays(day));
            reminder.AdvanceSchedule(now);
        }

        reminder.Status.Should().Be(ReminderStatus.Completed);
        reminder.NextOccurrenceAt.Should().BeNull();
        reminder.Version.Should().Be(4);
    }

    private static Reminder Create(
        Guid? id = null,
        Guid? teamId = null,
        string title = "Напоминание",
        string text = "Текст сообщения",
        string timeZoneId = TimeZoneId,
        RepeatUnit repeatUnit = RepeatUnit.None,
        int? repeatInterval = null,
        DateOnly? endLocalDate = null,
        Guid? createdByUserId = null,
        DateTimeOffset? createdAt = null)
    {
        return new Reminder(id ?? ReminderId, teamId ?? TeamId, title, text,
            new ReminderSchedule(StartDate, LocalTime, timeZoneId, repeatUnit, repeatInterval, endLocalDate),
            createdByUserId ?? AuthorId, createdAt ?? CreatedAt);
    }

    private static Reminder CreateRepeating(DateOnly? endLocalDate = null)
    {
        return Create(repeatUnit: RepeatUnit.Day, repeatInterval: 1, endLocalDate: endLocalDate);
    }

    private static Reminder CreateInStatus(ReminderStatus status)
    {
        var reminder = Create();

        switch (status)
        {
            case ReminderStatus.Active:
                break;

            case ReminderStatus.Paused:
                reminder.Pause(CreatedAt.AddMinutes(1));
                break;

            case ReminderStatus.Completed:
                reminder.AdvanceSchedule(FirstOccurrenceAt);
                break;

            case ReminderStatus.Deleted:
                reminder.Delete(CreatedAt.AddMinutes(1));
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(status));
        }

        return reminder;
    }

    private static Reminder CreateForOperation(string operation)
    {
        var reminder = operation == "AdvanceSchedule"
            ? CreateRepeating()
            : Create();

        // Предыдущее изменение нужно для проверки относительно UpdatedAt,
        // а не только относительно CreatedAt.
        var previousChangeAt = operation == "AdvanceSchedule"
            ? FirstOccurrenceAt
            : CreatedAt.AddMinutes(1);

        reminder.UpdateContent(
            "Предыдущее название",
            reminder.Text,
            previousChangeAt);

        if (operation == "Resume")
            reminder.Pause(CreatedAt.AddMinutes(1));

        return reminder;
    }

    private static void ChangeSchedule(
        Reminder reminder,
        DateTimeOffset updatedAt)
    {
        reminder.ChangeSchedule(
            new ReminderSchedule(StartDate.AddDays(1), new TimeOnly(18, 0), "UTC", RepeatUnit.None, null, null),
            updatedAt);
    }

    private static void Execute(
        Reminder reminder,
        string operation,
        DateTimeOffset updatedAt)
    {
        switch (operation)
        {
            case "UpdateContent":
                reminder.UpdateContent("Новое название", "Новый текст", updatedAt);
                break;

            case "ChangeSchedule":
                ChangeSchedule(
                    reminder,
                    updatedAt);
                break;

            case "Pause":
                reminder.Pause(updatedAt);
                break;

            case "Resume":
                reminder.Resume(updatedAt);
                break;

            case "AdvanceSchedule":
                reminder.AdvanceSchedule(updatedAt);
                break;

            case "Delete":
                reminder.Delete(updatedAt);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }

    private static object Snapshot(Reminder reminder)
    {
        return new
        {
            reminder.Id,
            reminder.TeamId,
            reminder.Title,
            reminder.Text,
            reminder.StartLocalDate,
            reminder.LocalTime,
            reminder.TimeZoneId,
            reminder.RepeatUnit,
            reminder.RepeatInterval,
            reminder.EndLocalDate,
            reminder.NextOccurrenceAt,
            reminder.Status,
            reminder.CreatedByUserId,
            reminder.CreatedAt,
            reminder.UpdatedAt,
            reminder.Version
        };
    }
}

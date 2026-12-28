using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;
using ReminderService.Domain.Scheduling;

namespace ReminderService.Domain.Entities;

public class Reminder
{
    public Reminder(
        Guid id,
        Guid teamId,
        string title,
        string text,
        DateOnly startLocalDate,
        TimeOnly localTime,
        string timeZoneId,
        RepeatUnit repeatUnit,
        int? repeatInterval,
        DateOnly? endLocalDate,
        Guid createdByUserId,
        DateTimeOffset createdAt)
    {
        ValidateId(id);
        ValidateTeamId(teamId);
        ValidateCreatedByUserId(createdByUserId);
        ValidateContent(title, text);

        var schedule = new ReminderSchedule(
            startLocalDate,
            localTime,
            timeZoneId,
            repeatUnit,
            repeatInterval,
            endLocalDate);

        var nextOccurrenceAt = ValidateFirstFutureOccurrence(schedule, createdAt);

        Id = id;
        TeamId = teamId;
        Title = title.Trim();
        Text = text;

        StartLocalDate = startLocalDate;
        LocalTime = localTime;
        TimeZoneId = timeZoneId;
        RepeatUnit = repeatUnit;
        RepeatInterval = repeatInterval;
        EndLocalDate = endLocalDate;

        NextOccurrenceAt = nextOccurrenceAt;
        Status = ReminderStatus.Active;

        CreatedByUserId = createdByUserId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        Version = 1;
    }

    public Guid Id { get; private set; }
    public Guid TeamId { get; private set; }
    public string Title { get; private set; }
    public string Text { get; private set; }

    public DateOnly StartLocalDate { get; private set; }
    public TimeOnly LocalTime { get; private set; }
    public string TimeZoneId { get; private set; }
    public RepeatUnit RepeatUnit { get; private set; }
    public int? RepeatInterval { get; private set; }
    public DateOnly? EndLocalDate { get; private set; }

    public DateTimeOffset? NextOccurrenceAt { get; private set; }
    public ReminderStatus Status { get; private set; }

    public Guid CreatedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public long Version { get; private set; }

    public void UpdateContent(
        string title,
        string text,
        DateTimeOffset updatedAt)
    {
        ValidateNotDeleted();
        ValidateContent(title, text);
        ValidateChangeTime(updatedAt);

        var normalizedTitle = title.Trim();
        if (Title == normalizedTitle && Text == text)
            return;

        Title = normalizedTitle;
        Text = text;

        Touch(updatedAt);
    }

    public void ChangeSchedule(
        DateOnly startLocalDate,
        TimeOnly localTime,
        string timeZoneId,
        RepeatUnit repeatUnit,
        int? repeatInterval,
        DateOnly? endLocalDate,
        DateTimeOffset updatedAt)
    {
        ValidateNotDeleted();
        ValidateChangeTime(updatedAt);

        var schedule = new ReminderSchedule(
            startLocalDate,
            localTime,
            timeZoneId,
            repeatUnit,
            repeatInterval,
            endLocalDate);

        if (schedule == GetSchedule())
            return;

        var firstOccurrenceAt = ValidateFirstFutureOccurrence(schedule, updatedAt);

        StartLocalDate = startLocalDate;
        LocalTime = localTime;
        TimeZoneId = timeZoneId;
        RepeatUnit = repeatUnit;
        RepeatInterval = repeatInterval;
        EndLocalDate = endLocalDate;
        NextOccurrenceAt = Status == ReminderStatus.Paused ? null : firstOccurrenceAt;

        if (Status == ReminderStatus.Completed)
            Status = ReminderStatus.Active;

        Touch(updatedAt);
    }

    public void Pause(DateTimeOffset updatedAt)
    {
        ValidateNotDeleted();
        ValidateScheduleEditable();
        ValidateChangeTime(updatedAt);

        if (Status == ReminderStatus.Paused)
            return;

        Status = ReminderStatus.Paused;
        NextOccurrenceAt = null;

        Touch(updatedAt);
    }

    public void Resume(DateTimeOffset updatedAt)
    {
        ValidateNotDeleted();
        ValidateChangeTime(updatedAt);

        if (Status == ReminderStatus.Active)
            return;

        ValidateResumeState();

        NextOccurrenceAt = ValidateNextOccurrence(updatedAt);
        Status = ReminderStatus.Active;

        Touch(updatedAt);
    }

    public void AdvanceSchedule(DateTimeOffset updatedAt)
    {
        ValidateNotDeleted();
        var currentOccurrenceAt = ValidateScheduleAdvance(updatedAt);

        var schedule = new ReminderSchedule(
            StartLocalDate,
            LocalTime,
            TimeZoneId,
            RepeatUnit,
            RepeatInterval,
            EndLocalDate);

        NextOccurrenceAt = ScheduleCalculator.FindAfter(schedule, currentOccurrenceAt);

        if (!NextOccurrenceAt.HasValue)
            Status = ReminderStatus.Completed;

        Touch(updatedAt);
    }

    public void Delete(DateTimeOffset updatedAt)
    {
        ValidateChangeTime(updatedAt);

        if (Status == ReminderStatus.Deleted)
            return;

        Status = ReminderStatus.Deleted;
        NextOccurrenceAt = null;

        Touch(updatedAt);
    }

    private void ValidateNotDeleted()
    {
        if (Status == ReminderStatus.Deleted)
            throw new DomainRuleException(
                DomainError.ReminderDeleted,
                "Нельзя изменить удалённое напоминание.");
    }

    private ReminderSchedule GetSchedule()
    {
        return new ReminderSchedule(
            StartLocalDate,
            LocalTime,
            TimeZoneId,
            RepeatUnit,
            RepeatInterval,
            EndLocalDate);
    }

    private static DateTimeOffset ValidateFirstFutureOccurrence(
        ReminderSchedule schedule,
        DateTimeOffset now)
    {
        // Проверяем именно первый срок, не пропуская прошлые повторы.
        var firstOccurrenceAt = ScheduleCalculator.FindOnOrAfter(
            schedule,
            DateTimeOffset.MinValue);

        if (!firstOccurrenceAt.HasValue || firstOccurrenceAt.Value <= now)
            throw new DomainValidationException(
                DomainValidationError.InvalidStartLocalDate,
                "Первое срабатывание расписания должно быть строго в будущем.");

        return firstOccurrenceAt.Value;
    }

    private void ValidateScheduleEditable()
    {
        if (Status is not (ReminderStatus.Active or ReminderStatus.Paused))
            throw new DomainRuleException(
                DomainError.InvalidReminderState,
                "Операция доступна только для активного напоминания " +
                "или напоминания на паузе.");
    }

    private void ValidateChangeTime(DateTimeOffset updatedAt)
    {
        if (updatedAt < UpdatedAt)
            throw new ArgumentException(
                "Дата изменения не может быть раньше предыдущего изменения.",
                nameof(updatedAt));
    }

    private void Touch(DateTimeOffset updatedAt)
    {
        UpdatedAt = updatedAt;
        Version++;
    }

    private static void ValidateContent(string title, string text)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainValidationException(
                DomainValidationError.InvalidTitle,
                "Название напоминания не должно быть пустым.");

        if (string.IsNullOrWhiteSpace(text))
            throw new DomainValidationException(
                DomainValidationError.InvalidText,
                "Текст напоминания не должен быть пустым.");

        var normalizedTitle = title.Trim();

        if (normalizedTitle.Length > 200)
            throw new DomainValidationException(
                DomainValidationError.InvalidTitle,
                "Название не должно быть длиннее 200 единиц UTF-16.");

        if (normalizedTitle.IndexOfAny(['\r', '\n', '\v', '\f', '\u0085', '\u2028', '\u2029']) >= 0)
            throw new DomainValidationException(
                DomainValidationError.InvalidTitle,
                "Название не должно содержать переносы строк.");

        if (text.Length > 3800)
            throw new DomainValidationException(
                DomainValidationError.InvalidText,
                "Текст не должен быть длиннее 3800 единиц UTF-16.");
    }

    private static void ValidateId(Guid id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор напоминания не должен быть пустым.",
                nameof(id));
    }

    private static void ValidateTeamId(Guid teamId)
    {
        if (teamId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор команды не должен быть пустым.",
                nameof(teamId));
    }

    private static void ValidateCreatedByUserId(Guid createdByUserId)
    {
        if (createdByUserId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор автора не должен быть пустым.",
                nameof(createdByUserId));
    }

    private void ValidateResumeState()
    {
        if (Status != ReminderStatus.Paused)
            throw new DomainRuleException(
                DomainError.InvalidReminderState,
                "Возобновить можно только напоминание на паузе.");
    }

    private DateTimeOffset ValidateNextOccurrence(DateTimeOffset updatedAt)
    {
        return ScheduleCalculator.FindAfter(GetSchedule(), updatedAt)
               ?? throw new DomainRuleException(
                   DomainError.NoFutureOccurrences,
                   "В расписании нет будущих срабатываний.");
    }

    private DateTimeOffset ValidateScheduleAdvance(DateTimeOffset updatedAt)
    {
        if (Status != ReminderStatus.Active)
            throw new DomainRuleException(
                DomainError.InvalidReminderState,
                "Продвинуть можно только активное расписание.");

        ValidateChangeTime(updatedAt);

        var currentOccurrenceAt = NextOccurrenceAt!.Value;
        if (updatedAt < currentOccurrenceAt)
            throw new DomainRuleException(
                DomainError.InvalidReminderState,
                "Время текущего срабатывания ещё не наступило.");

        return currentOccurrenceAt;
    }
}

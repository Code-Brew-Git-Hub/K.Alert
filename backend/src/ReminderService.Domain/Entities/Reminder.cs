using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;
using ReminderService.Domain.Scheduling;

namespace ReminderService.Domain.Entities;

public class Reminder
{
    private const int MaxTitleLength = 200;
    private const int MaxTextLength = 3800;

    // EF Core загружает сохранённое расписание из отдельных столбцов.
    private Reminder()
    {
    }

    public Reminder(
        Guid id,
        Guid teamId,
        string title,
        string text,
        ReminderSchedule schedule,
        Guid createdByUserId,
        DateTimeOffset createdAt)
    {
        DomainValidator.ValidateId(id, "Идентификатор напоминания");
        DomainValidator.ValidateId(teamId, "Идентификатор команды");
        DomainValidator.ValidateId(createdByUserId, "Идентификатор автора");
        var normalizedTitle = ValidateContentAndNormalizeTitle(title, text);

        ArgumentNullException.ThrowIfNull(schedule);

        var nextOccurrenceAt = GetFirstFutureOccurrenceOrThrow(schedule, createdAt);

        Id = id;
        TeamId = teamId;
        Title = normalizedTitle;
        Text = text;

        ApplySchedule(schedule);

        NextOccurrenceAt = nextOccurrenceAt;
        Status = ReminderStatus.Active;

        CreatedByUserId = createdByUserId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        Version = 1;
    }

    public Guid Id { get; private set; }
    public Guid TeamId { get; private set; }
    public string Title { get; private set; } = null!;
    public string Text { get; private set; } = null!;

    public DateOnly StartLocalDate { get; private set; }
    public TimeOnly LocalTime { get; private set; }
    public string TimeZoneId { get; private set; } = null!;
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
        var normalizedTitle = ValidateContentAndNormalizeTitle(title, text);
        ValidateChangeTime(updatedAt);

        if (Title == normalizedTitle && Text == text)
            return;

        Title = normalizedTitle;
        Text = text;

        Touch(updatedAt);
    }

    public void ChangeSchedule(
        ReminderSchedule schedule,
        DateTimeOffset updatedAt)
    {
        ValidateNotDeleted();
        ValidateChangeTime(updatedAt);

        ArgumentNullException.ThrowIfNull(schedule);

        if (schedule == GetSchedule())
            return;

        var firstOccurrenceAt = GetFirstFutureOccurrenceOrThrow(schedule, updatedAt);

        ApplySchedule(schedule);
        NextOccurrenceAt = Status == ReminderStatus.Paused ? null : firstOccurrenceAt;

        if (Status == ReminderStatus.Completed)
            Status = ReminderStatus.Active;

        Touch(updatedAt);
    }

    public void Pause(DateTimeOffset updatedAt)
    {
        ValidateNotDeleted();
        ValidatePauseState();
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

        NextOccurrenceAt = GetNextOccurrenceOrThrow(updatedAt);
        Status = ReminderStatus.Active;

        Touch(updatedAt);
    }

    public void AdvanceSchedule(DateTimeOffset updatedAt)
    {
        ValidateNotDeleted();
        var currentOccurrenceAt = GetDueOccurrenceOrThrow(updatedAt);

        NextOccurrenceAt = ScheduleCalculator.FindAfter(GetSchedule(), currentOccurrenceAt);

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

    private void ApplySchedule(ReminderSchedule schedule)
    {
        StartLocalDate = schedule.StartLocalDate;
        LocalTime = schedule.LocalTime;
        TimeZoneId = schedule.TimeZoneId;
        RepeatUnit = schedule.RepeatUnit;
        RepeatInterval = schedule.RepeatInterval;
        EndLocalDate = schedule.EndLocalDate;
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

    private static DateTimeOffset GetFirstFutureOccurrenceOrThrow(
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

    private void ValidatePauseState()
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

    private static string ValidateContentAndNormalizeTitle(string title, string text)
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

        if (normalizedTitle.Length > MaxTitleLength)
            throw new DomainValidationException(
                DomainValidationError.InvalidTitle,
                $"Название не должно быть длиннее {MaxTitleLength} единиц UTF-16.");

        if (normalizedTitle.IndexOfAny(['\r', '\n', '\v', '\f', '\u0085', '\u2028', '\u2029']) >= 0)
            throw new DomainValidationException(
                DomainValidationError.InvalidTitle,
                "Название не должно содержать переносы строк.");

        if (text.Length > MaxTextLength)
            throw new DomainValidationException(
                DomainValidationError.InvalidText,
                $"Текст не должен быть длиннее {MaxTextLength} единиц UTF-16.");

        return normalizedTitle;
    }

    private void ValidateResumeState()
    {
        if (Status != ReminderStatus.Paused)
            throw new DomainRuleException(
                DomainError.InvalidReminderState,
                "Возобновить можно только напоминание на паузе.");
    }

    private DateTimeOffset GetNextOccurrenceOrThrow(DateTimeOffset updatedAt)
    {
        return ScheduleCalculator.FindAfter(GetSchedule(), updatedAt)
               ?? throw new DomainRuleException(
                   DomainError.NoFutureOccurrences,
                   "В расписании нет будущих срабатываний.");
    }

    private DateTimeOffset GetDueOccurrenceOrThrow(DateTimeOffset updatedAt)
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

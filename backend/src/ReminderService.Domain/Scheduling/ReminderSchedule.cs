using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Scheduling;

public sealed record ReminderSchedule(
    DateOnly StartLocalDate,
    TimeOnly LocalTime,
    string TimeZoneId,
    RepeatUnit RepeatUnit,
    int? RepeatInterval,
    DateOnly? EndLocalDate)
{
    internal TimeZoneInfo ValidateAndGetTimeZone()
    {
        var timeZone = ValidateAndResolveTimeZone();
        ValidateRepeatUnit();
        ValidateRepeatInterval();
        ValidateDateRange();

        return timeZone;
    }

    private TimeZoneInfo ValidateAndResolveTimeZone()
    {
        if (string.IsNullOrWhiteSpace(TimeZoneId))
            throw new DomainValidationException(
                DomainValidationError.InvalidTimeZoneId,
                "Часовой пояс не должен быть пустым.");

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(TimeZoneId, out var timeZone)
            || !timeZone.HasIanaId)
            throw new DomainValidationException(
                DomainValidationError.InvalidTimeZoneId,
                "Укажите поддерживаемый идентификатор часового пояса IANA.");

        return timeZone;
    }

    private void ValidateRepeatUnit()
    {
        if (!Enum.IsDefined(RepeatUnit))
            throw new DomainValidationException(
                DomainValidationError.InvalidRepeatUnit,
                "Указана неизвестная единица повторения.");
    }

    private void ValidateRepeatInterval()
    {
        if (RepeatUnit == RepeatUnit.None)
        {
            if (RepeatInterval.HasValue)
                throw new DomainValidationException(
                    DomainValidationError.InvalidRepeatInterval,
                    "Для разового напоминания интервал должен отсутствовать.");
        }
        else if (!RepeatInterval.HasValue || RepeatInterval.Value < 1)
        {
            throw new DomainValidationException(
                DomainValidationError.InvalidRepeatInterval,
                "Интервал повторения должен быть не меньше единицы.");
        }
    }

    private void ValidateDateRange()
    {
        if (EndLocalDate.HasValue && EndLocalDate.Value < StartLocalDate)
            throw new DomainValidationException(
                DomainValidationError.InvalidEndLocalDate,
                "Дата окончания не может быть раньше даты начала.");
    }
}

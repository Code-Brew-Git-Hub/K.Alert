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
    internal static TimeZoneInfo Validate(
        DateOnly startLocalDate,
        string timeZoneId,
        RepeatUnit repeatUnit,
        int? repeatInterval,
        DateOnly? endLocalDate)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            throw new DomainValidationException(
                DomainValidationError.InvalidTimeZoneId,
                "Часовой пояс не должен быть пустым.");

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var timeZone)
            || !timeZone.HasIanaId)
            throw new DomainValidationException(
                DomainValidationError.InvalidTimeZoneId,
                "Укажите поддерживаемый идентификатор часового пояса IANA.");

        if (!Enum.IsDefined(repeatUnit))
            throw new DomainValidationException(
                DomainValidationError.InvalidRepeatUnit,
                "Указана неизвестная единица повторения.");

        if (repeatUnit == RepeatUnit.None)
        {
            if (repeatInterval.HasValue)
                throw new DomainValidationException(
                    DomainValidationError.InvalidRepeatInterval,
                    "Для разового напоминания интервал должен отсутствовать.");
        }
        else if (!repeatInterval.HasValue || repeatInterval.Value < 1)
        {
            throw new DomainValidationException(
                DomainValidationError.InvalidRepeatInterval,
                "Интервал повторения должен быть не меньше единицы.");
        }

        if (endLocalDate.HasValue && endLocalDate.Value < startLocalDate)
            throw new DomainValidationException(
                DomainValidationError.InvalidEndLocalDate,
                "Дата окончания не может быть раньше даты начала.");

        return timeZone;
    }
}

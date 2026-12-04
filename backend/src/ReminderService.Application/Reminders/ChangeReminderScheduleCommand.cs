using ReminderService.Application.Errors;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Reminders;

public sealed record ChangeReminderScheduleCommand(
    Guid TeamId,
    Guid ReminderId,
    long Version,
    DateOnly StartLocalDate,
    TimeOnly LocalTime,
    string TimeZoneId,
    RepeatUnit RepeatUnit,
    int? RepeatInterval,
    DateOnly? EndLocalDate)
{
    internal void Validate()
    {
        if (TeamId == Guid.Empty)
            throw new ApplicationValidationException("teamId", "Укажите идентификатор команды.");
        if (ReminderId == Guid.Empty)
            throw new ApplicationValidationException("reminderId", "Укажите идентификатор напоминания.");
        if (Version < 1)
            throw new ApplicationValidationException("version", "Версия должна быть положительным числом.");
    }
}

using ReminderService.Application.Errors;

namespace ReminderService.Application.Reminders;

public sealed record ReminderStateCommand(Guid TeamId, Guid ReminderId, long Version)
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

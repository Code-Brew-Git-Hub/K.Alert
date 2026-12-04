using ReminderService.Application.Common;
using ReminderService.Application.Errors;

namespace ReminderService.Application.Reminders;

public sealed record UpdateReminderContentCommand(
    Guid TeamId,
    Guid ReminderId,
    long Version,
    OptionalField<string> Title = default,
    OptionalField<string> Text = default)
{
    internal void Validate()
    {
        if (TeamId == Guid.Empty)
            throw new ApplicationValidationException("teamId", "Укажите идентификатор команды.");
        if (ReminderId == Guid.Empty)
            throw new ApplicationValidationException("reminderId", "Укажите идентификатор напоминания.");
        if (Version < 1)
            throw new ApplicationValidationException("version", "Версия должна быть положительным числом.");
        if (!Title.IsSpecified && !Text.IsSpecified)
            throw new ApplicationValidationException("title", "Передайте название или текст.");
        if (Title.IsSpecified && Title.Value is null)
            throw new ApplicationValidationException("title", "Название не может быть null.");
        if (Text.IsSpecified && Text.Value is null)
            throw new ApplicationValidationException("text", "Текст не может быть null.");
    }
}

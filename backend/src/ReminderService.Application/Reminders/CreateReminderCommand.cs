using ReminderService.Domain.Enums;

namespace ReminderService.Application.Reminders;

public sealed record CreateReminderCommand(
    Guid TeamId,
    string Title,
    string Text,
    DateOnly StartLocalDate,
    TimeOnly LocalTime,
    string TimeZoneId,
    RepeatUnit RepeatUnit,
    int? RepeatInterval,
    DateOnly? EndLocalDate);

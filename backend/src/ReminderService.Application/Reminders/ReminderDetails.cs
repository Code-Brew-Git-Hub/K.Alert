using ReminderService.Domain.Enums;

namespace ReminderService.Application.Reminders;

public sealed record ReminderDetails(
    Guid Id,
    Guid TeamId,
    string Title,
    string Text,
    DateOnly StartLocalDate,
    TimeOnly LocalTime,
    string TimeZoneId,
    RepeatUnit RepeatUnit,
    int? RepeatInterval,
    DateOnly? EndLocalDate,
    DateTimeOffset? NextOccurrenceAt,
    ReminderStatus Status,
    Guid CreatedByUserId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version);

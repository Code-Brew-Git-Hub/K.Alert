using ReminderService.Domain.Entities;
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
    long Version)
{
    public static ReminderDetails From(Reminder reminder)
    {
        return new ReminderDetails(
            reminder.Id, reminder.TeamId, reminder.Title, reminder.Text,
            reminder.StartLocalDate, reminder.LocalTime, reminder.TimeZoneId,
            reminder.RepeatUnit, reminder.RepeatInterval, reminder.EndLocalDate,
            reminder.NextOccurrenceAt, reminder.Status, reminder.CreatedByUserId,
            reminder.CreatedAt, reminder.UpdatedAt, reminder.Version);
    }
}

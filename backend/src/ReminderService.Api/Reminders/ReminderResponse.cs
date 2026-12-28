using System.Globalization;
using ReminderService.Api.Http;
using ReminderService.Application.Reminders;

namespace ReminderService.Api.Reminders;

internal sealed record ReminderResponse(
    Guid Id,
    Guid TeamId,
    string Title,
    string Text,
    DateOnly StartLocalDate,
    string LocalTime,
    string TimeZoneId,
    string RepeatUnit,
    int? RepeatInterval,
    DateOnly? EndLocalDate,
    DateTime? NextOccurrenceAt,
    string Status,
    Guid CreatedByUserId,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string Version)
{
    public static ReminderResponse From(ReminderDetails reminder)
    {
        return new ReminderResponse(reminder.Id, reminder.TeamId, reminder.Title, reminder.Text,
            reminder.StartLocalDate,
            reminder.LocalTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture), reminder.TimeZoneId,
            reminder.RepeatUnit.ToString(), reminder.RepeatInterval, reminder.EndLocalDate,
            reminder.NextOccurrenceAt is { } next ? ApiTimestamp.ToUtc(next) : null, reminder.Status.ToString(),
            reminder.CreatedByUserId, ApiTimestamp.ToUtc(reminder.CreatedAt), ApiTimestamp.ToUtc(reminder.UpdatedAt),
            reminder.Version.ToString(CultureInfo.InvariantCulture));
    }
}

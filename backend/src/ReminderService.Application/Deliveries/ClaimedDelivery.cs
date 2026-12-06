using ReminderService.Domain.Enums;

namespace ReminderService.Application.Deliveries;

public sealed record ClaimedDelivery(
    Guid DeliveryId,
    Guid OccurrenceId,
    DateTimeOffset ScheduledAt,
    ChannelType ChannelType,
    string Destination,
    string TitleSnapshot,
    string TextSnapshot,
    int AttemptCount,
    Guid ClaimToken,
    DateTimeOffset LeaseUntil);

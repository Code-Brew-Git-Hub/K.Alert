using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public sealed record OccurrenceWithDeliveries(
    ReminderOccurrence Occurrence,
    IReadOnlyList<DeliveryForManagement> Deliveries);

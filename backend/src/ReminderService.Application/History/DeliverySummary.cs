using ReminderService.Application.Deliveries;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.History;

public sealed record DeliverySummary(
    int TotalCount,
    int PendingCount,
    int ProcessingCount,
    int RetryScheduledCount,
    int SentCount,
    int BlockedCount,
    int CancelledCount)
{
    public static DeliverySummary From(IReadOnlyList<DeliveryDetails> deliveries)
    {
        var counts = deliveries.GroupBy(x => x.Status).ToDictionary(x => x.Key, x => x.Count());
        return new DeliverySummary(deliveries.Count,
            counts.GetValueOrDefault(DeliveryStatus.Pending),
            counts.GetValueOrDefault(DeliveryStatus.Processing),
            counts.GetValueOrDefault(DeliveryStatus.RetryScheduled),
            counts.GetValueOrDefault(DeliveryStatus.Sent),
            counts.GetValueOrDefault(DeliveryStatus.Blocked),
            counts.GetValueOrDefault(DeliveryStatus.Cancelled));
    }
}

using ReminderService.Application.Deliveries;
using ReminderService.Domain.Entities;

namespace ReminderService.Application.History;

public sealed record OccurrenceDetails : OccurrenceListItem
{
    public OccurrenceDetails(ReminderOccurrence occurrence, IReadOnlyList<DeliveryDetails> deliveries)
        : base(occurrence.Id, occurrence.ReminderId, occurrence.ScheduledAt,
            occurrence.TitleSnapshot, occurrence.TextSnapshot, occurrence.CreatedAt,
            DeliverySummary.From(deliveries))
    {
        Deliveries = Array.AsReadOnly(deliveries.ToArray());
    }

    public IReadOnlyList<DeliveryDetails> Deliveries { get; }
}

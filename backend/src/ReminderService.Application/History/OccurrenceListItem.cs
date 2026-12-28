namespace ReminderService.Application.History;

public record OccurrenceListItem(
    Guid Id,
    Guid ReminderId,
    DateTimeOffset ScheduledAt,
    string TitleSnapshot,
    string TextSnapshot,
    DateTimeOffset CreatedAt,
    DeliverySummary DeliverySummary)
{
    public bool IsFullyDelivered => DeliverySummary.TotalCount > 0
                                    && DeliverySummary.SentCount == DeliverySummary.TotalCount;

    public bool IsSkipped => DeliverySummary.TotalCount == 0;
}

using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Common;
using ReminderService.Application.History;

namespace ReminderService.Infrastructure.Persistence.Reminders;

internal sealed class OccurrenceHistoryReader(ReminderServiceDbContext dbContext) : IOccurrenceHistoryReader
{
    public async Task<PagedResult<OccurrenceListItem>> ListAsync(
        Guid teamId, ListOccurrencesQuery query, CancellationToken cancellationToken)
    {
        var reminderId = query.ReminderId.GetValueOrDefault();
        var scheduledFrom = query.ScheduledFrom?.ToUniversalTime() ?? DateTimeOffset.MinValue;
        var scheduledTo = query.ScheduledTo?.ToUniversalTime() ?? DateTimeOffset.MaxValue;

        // Count and page share a snapshot. Aggregate deliveries only for the selected page.
        var rows = await dbContext.Database.SqlQuery<HistoryRow>($"""
                                                                  WITH filtered AS NOT MATERIALIZED (
                                                                      SELECT o.* FROM reminder_occurrences o
                                                                      JOIN reminders r ON r.id = o.reminder_id
                                                                      WHERE r.team_id = {teamId}
                                                                          AND ({query.ReminderId == null} OR o.reminder_id = {reminderId})
                                                                          AND o.scheduled_at >= {scheduledFrom} AND o.scheduled_at <= {scheduledTo}
                                                                  )
                                                                  SELECT page.id AS "Id", page.reminder_id AS "ReminderId", page.scheduled_at AS "ScheduledAt",
                                                                      page.title_snapshot AS "TitleSnapshot", page.text_snapshot AS "TextSnapshot",
                                                                      page.created_at AS "CreatedAt", totals.count AS "TotalCount", summary.*
                                                                  FROM (SELECT count(*) FROM filtered) totals
                                                                  LEFT JOIN LATERAL (
                                                                      SELECT * FROM filtered ORDER BY scheduled_at DESC, id LIMIT {query.PageSize} OFFSET {query.Offset}
                                                                  ) page ON true
                                                                  CROSS JOIN LATERAL (
                                                                      SELECT count(*)::int AS "DeliveryCount",
                                                                          (count(*) FILTER (WHERE status = 'Pending'))::int AS "PendingCount",
                                                                          (count(*) FILTER (WHERE status = 'Processing'))::int AS "ProcessingCount",
                                                                          (count(*) FILTER (WHERE status = 'RetryScheduled'))::int AS "RetryScheduledCount",
                                                                          (count(*) FILTER (WHERE status = 'Sent'))::int AS "SentCount",
                                                                          (count(*) FILTER (WHERE status = 'Blocked'))::int AS "BlockedCount",
                                                                          (count(*) FILTER (WHERE status = 'Cancelled'))::int AS "CancelledCount"
                                                                      FROM deliveries WHERE occurrence_id = page.id
                                                                  ) summary
                                                                  ORDER BY page.scheduled_at DESC, page.id
                                                                  """).ToListAsync(cancellationToken);

        var items = rows.Where(row => row.Id.HasValue).Select(row => row.ToItem()).ToArray();
        return new PagedResult<OccurrenceListItem>(items, query.Page, query.PageSize, rows[0].TotalCount);
    }

    public async Task<OccurrenceWithDeliveries?> GetForTeamAsync(
        Guid teamId, Guid occurrenceId, CancellationToken cancellationToken)
    {
        var deliveries =
            from delivery in dbContext.Deliveries.AsNoTracking()
            join channel in dbContext.DeliveryChannels.AsNoTracking() on delivery.ChannelId equals channel.Id
            select new { Delivery = delivery, ChannelName = channel.Name };

        var rows = await (
                from occurrence in dbContext.ReminderOccurrences.AsNoTracking()
                join reminder in dbContext.Reminders.AsNoTracking() on occurrence.ReminderId equals reminder.Id
                where occurrence.Id == occurrenceId && reminder.TeamId == teamId
                join delivery in deliveries on occurrence.Id equals delivery.Delivery.OccurrenceId into joined
                from delivery in joined.DefaultIfEmpty()
                orderby delivery.Delivery.CreatedAt, delivery.Delivery.Id
                select new { Occurrence = occurrence, delivery.Delivery, delivery.ChannelName })
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return null;

        var details = rows.Where(row => row.Delivery is not null)
            .Select(row => new DeliveryForManagement(row.Delivery, row.ChannelName)).ToArray();
        return new OccurrenceWithDeliveries(rows[0].Occurrence, details);
    }

    private sealed class HistoryRow
    {
        public Guid? Id { get; set; }
        public Guid? ReminderId { get; set; }
        public DateTimeOffset? ScheduledAt { get; set; }
        public string? TitleSnapshot { get; set; }
        public string? TextSnapshot { get; set; }
        public DateTimeOffset? CreatedAt { get; set; }
        public long TotalCount { get; set; }
        public int DeliveryCount { get; set; }
        public int PendingCount { get; set; }
        public int ProcessingCount { get; set; }
        public int RetryScheduledCount { get; set; }
        public int SentCount { get; set; }
        public int BlockedCount { get; set; }
        public int CancelledCount { get; set; }

        public OccurrenceListItem ToItem()
        {
            return new OccurrenceListItem(Id!.Value, ReminderId!.Value, ScheduledAt!.Value, TitleSnapshot!,
                TextSnapshot!, CreatedAt!.Value, new DeliverySummary(DeliveryCount, PendingCount, ProcessingCount,
                    RetryScheduledCount, SentCount, BlockedCount, CancelledCount));
        }
    }
}

using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Deliveries;

internal sealed class DeliveryRepository(ReminderServiceDbContext dbContext) : IDeliveryRepository
{
    public async Task<DeliveryForManagement?> GetForTeamUpdateAsync(
        Guid teamId, Guid deliveryId, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        var rows = await dbContext.Deliveries.FromSql($"""
                                                       SELECT d.* FROM deliveries d
                                                       JOIN reminder_occurrences o ON o.id = d.occurrence_id
                                                       JOIN reminders r ON r.id = o.reminder_id
                                                       WHERE d.id = {deliveryId} AND r.team_id = {teamId}
                                                       FOR UPDATE OF d
                                                       """).ToListAsync(cancellationToken);
        var delivery = rows.SingleOrDefault();
        if (delivery is null)
            return null;

        var channelName = await dbContext.DeliveryChannels.Where(channel => channel.Id == delivery.ChannelId)
            .Select(channel => channel.Name).SingleAsync(cancellationToken);
        return new DeliveryForManagement(delivery, channelName);
    }

    public async Task<Delivery?> GetForUpdateAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        var rows = await dbContext.Deliveries.FromSql($"""
                                                       SELECT * FROM deliveries WHERE id = {deliveryId} FOR UPDATE
                                                       """).ToListAsync(cancellationToken);
        return rows.SingleOrDefault();
    }

    public async Task<IReadOnlyList<DeliveryForClaim>> ListReadyForUpdateAsync(
        DateTimeOffset readyAt, int maxCount, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        var utc = readyAt.ToUniversalTime();
        var deliveries = await dbContext.Deliveries.FromSql($"""
                                                             SELECT d.* FROM deliveries d
                                                             JOIN reminder_occurrences o ON o.id = d.occurrence_id
                                                             WHERE (d.status IN ('Pending', 'RetryScheduled') AND d.next_attempt_at <= {utc})
                                                                 OR (d.status = 'Processing' AND d.lease_until <= {utc})
                                                             ORDER BY o.scheduled_at, d.id
                                                             LIMIT {maxCount}
                                                             FOR UPDATE OF d SKIP LOCKED
                                                             """).ToListAsync(cancellationToken);
        if (deliveries.Count == 0)
            return [];

        var occurrenceIds = deliveries.Select(delivery => delivery.OccurrenceId).Distinct().ToArray();
        var occurrences = await dbContext.ReminderOccurrences.AsNoTracking()
            .Where(occurrence => occurrenceIds.Contains(occurrence.Id))
            .ToDictionaryAsync(occurrence => occurrence.Id, cancellationToken);
        return deliveries.Select(delivery => new DeliveryForClaim(delivery, occurrences[delivery.OccurrenceId]))
            .ToArray();
    }

    public async Task AddAsync(Delivery delivery, CancellationToken cancellationToken)
    {
        await dbContext.Deliveries.AddAsync(delivery, cancellationToken);
    }
}

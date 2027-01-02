using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Infrastructure.Persistence.Channels.Telegram;

namespace ReminderService.Infrastructure.Persistence;

internal sealed class MaintenanceStore(ReminderServiceDbContext dbContext) : IMaintenanceStore
{
    private const int BatchSize = 256;

    public Task<int> DeleteInactiveSessionsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        return dbContext.UserSessions.Where(session => session.RevokedAt != null || session.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<int> DeleteOldChatConnectionsAsync(DateTimeOffset cutoff, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        var eligible = dbContext.TelegramChatConnectionRequests
            .Where(request => (request.CompletedAt ?? request.ExpiresAt) <= cutoff);
        var candidates = await eligible.Select(request => request.Id).ToListAsync(cancellationToken);

        var deleted = 0;
        foreach (var id in candidates)
        {
            var key = TelegramConfirmationLock.GetKey(id);
            var acquired = await dbContext.Database.SqlQuery<bool>(
                $"SELECT pg_try_advisory_xact_lock({key}) AS \"Value\"").SingleAsync(cancellationToken);
            if (acquired)
                deleted += await eligible.Where(request => request.Id == id).ExecuteDeleteAsync(cancellationToken);
        }

        return deleted;
    }

    public async Task<int> DeleteOldDeliveryHistoryAsync(DateTimeOffset cutoff, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        var utc = cutoff.ToUniversalTime();
        Guid? after = null;
        var deleted = 0;
        while (true)
        {
            var candidates = await LockOccurrenceCandidatesAsync(utc, after, cancellationToken);
            if (candidates.Count == 0)
                return deleted;

            var eligible = await LockDeliveriesAndRecheckAsync(utc, candidates.ToArray(), cancellationToken);
            if (eligible.Count > 0)
            {
                await dbContext.Deliveries.Where(delivery => eligible.Contains(delivery.OccurrenceId))
                    .ExecuteDeleteAsync(cancellationToken);
                deleted += await dbContext.ReminderOccurrences.Where(occurrence => eligible.Contains(occurrence.Id))
                    .ExecuteDeleteAsync(cancellationToken);
            }

            if (candidates.Count < BatchSize)
                return deleted;
            after = candidates[^1];
        }
    }

    private Task<List<Guid>> LockOccurrenceCandidatesAsync(
        DateTimeOffset cutoff, Guid? after, CancellationToken cancellationToken)
    {
        return dbContext.Database.SqlQuery<Guid>($"""
                                                  SELECT o.id AS "Value" FROM reminder_occurrences o
                                                  WHERE ({after is null} OR o.id > {after.GetValueOrDefault()})
                                                      AND (o.created_at <= {cutoff} OR EXISTS (
                                                          SELECT 1 FROM deliveries d WHERE d.occurrence_id = o.id))
                                                      AND NOT EXISTS (
                                                          SELECT 1 FROM deliveries d WHERE d.occurrence_id = o.id
                                                              AND NOT COALESCE(
                                                                  (d.status = 'Sent' AND d.sent_at <= {cutoff})
                                                                  OR (d.status = 'Cancelled' AND d.updated_at <= {cutoff}), false))
                                                  ORDER BY o.id
                                                  LIMIT {BatchSize}
                                                  FOR UPDATE OF o SKIP LOCKED
                                                  """).ToListAsync(cancellationToken);
    }

    private Task<List<Guid>> LockDeliveriesAndRecheckAsync(
        DateTimeOffset cutoff, Guid[] candidates, CancellationToken cancellationToken)
    {
        // The parent locks exclude new FK references. Leave the entire occurrence alone if
        // a delivery is locked elsewhere or its current state no longer permits deletion.
        return dbContext.Database.SqlQuery<Guid>($"""
                                                  WITH locked AS MATERIALIZED (
                                                      SELECT d.occurrence_id, COALESCE(
                                                          (d.status = 'Sent' AND d.sent_at <= {cutoff})
                                                          OR (d.status = 'Cancelled' AND d.updated_at <= {cutoff}), false) AS expired
                                                      FROM deliveries d WHERE d.occurrence_id = ANY({candidates})
                                                      FOR UPDATE OF d SKIP LOCKED
                                                  ),
                                                  summary AS (
                                                      SELECT occurrence_id, count(*) AS locked_count, bool_and(expired) AS all_expired
                                                      FROM locked GROUP BY occurrence_id
                                                  )
                                                  SELECT o.id AS "Value" FROM reminder_occurrences o
                                                  LEFT JOIN summary s ON s.occurrence_id = o.id
                                                  WHERE o.id = ANY({candidates})
                                                      AND COALESCE(s.locked_count, 0) = (
                                                          SELECT count(*) FROM deliveries d WHERE d.occurrence_id = o.id)
                                                      AND COALESCE(s.all_expired, o.created_at <= {cutoff})
                                                  """).ToListAsync(cancellationToken);
    }
}

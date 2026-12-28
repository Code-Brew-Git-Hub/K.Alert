using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Reminders;

internal sealed class ReminderRepository(ReminderServiceDbContext dbContext) : IReminderRepository
{
    public async Task<Reminder?> GetForTeamUpdateAsync(
        Guid teamId, Guid reminderId, CancellationToken cancellationToken, bool includeDeleted = false)
    {
        dbContext.RequireTransaction();
        var rows = await dbContext.Reminders.FromSql($"""
                                                      SELECT * FROM reminders
                                                      WHERE team_id = {teamId} AND id = {reminderId} AND ({includeDeleted} OR status <> 'Deleted')
                                                      FOR UPDATE
                                                      """).ToListAsync(cancellationToken);
        return rows.SingleOrDefault();
    }

    public async Task<Reminder?> GetNextDueForUpdateAsync(DateTimeOffset dueAt, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        var rows = await dbContext.Reminders.FromSql($"""
                                                      SELECT * FROM reminders
                                                      WHERE status = 'Active' AND next_occurrence_at <= {dueAt.ToUniversalTime()}
                                                      ORDER BY next_occurrence_at, id
                                                      LIMIT 1
                                                      FOR UPDATE SKIP LOCKED
                                                      """).ToListAsync(cancellationToken);
        return rows.SingleOrDefault();
    }

    public async Task AddAsync(Reminder reminder, CancellationToken cancellationToken)
    {
        await dbContext.Reminders.AddAsync(reminder, cancellationToken);
    }
}

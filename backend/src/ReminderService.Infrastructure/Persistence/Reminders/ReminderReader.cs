using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Common;
using ReminderService.Application.Reminders;
using ReminderService.Domain.Enums;

namespace ReminderService.Infrastructure.Persistence.Reminders;

internal sealed class ReminderReader(ReminderServiceDbContext dbContext) : IReminderReader
{
    public async Task<PagedResult<ReminderDetails>> ListAsync(
        Guid teamId, ListRemindersQuery query, CancellationToken cancellationToken)
    {
        var status = query.Status?.ToString() ?? string.Empty;
        var pattern = query.Search is null ? string.Empty : $"%{EscapeLikePattern(query.Search)}%";

        // The left join preserves the count when the requested page is empty.
        var page = dbContext.Database.SqlQuery<PageRow>($"""
                                                         WITH filtered AS NOT MATERIALIZED (
                                                             SELECT id, created_at FROM reminders
                                                             WHERE team_id = {teamId} AND status <> 'Deleted'
                                                                 AND ({status} = '' OR status = {status})
                                                                 AND ({pattern} = '' OR title ILIKE {pattern} ESCAPE '!')
                                                         )
                                                         SELECT page.id AS "ReminderId", page.created_at AS "CreatedAt", counts.total AS "TotalCount"
                                                         FROM (SELECT count(*) AS total FROM filtered) counts
                                                         LEFT JOIN LATERAL (
                                                             SELECT id, created_at FROM filtered
                                                             ORDER BY created_at DESC, id
                                                             LIMIT {query.PageSize} OFFSET {query.Offset}
                                                         ) page ON true
                                                         """);

        var rows = await (
            from row in page
            join reminder in dbContext.Reminders.AsNoTracking() on row.ReminderId equals reminder.Id into reminders
            from reminder in reminders.DefaultIfEmpty()
            orderby row.CreatedAt descending, row.ReminderId
            select new { row.TotalCount, Reminder = reminder }).ToListAsync(cancellationToken);

        var items = rows.Where(row => row.Reminder is not null)
            .Select(row => ReminderDetails.From(row.Reminder!)).ToArray();
        return new PagedResult<ReminderDetails>(items, query.Page, query.PageSize, rows[0].TotalCount);
    }

    public async Task<ReminderDetails?> GetForTeamAsync(
        Guid teamId, Guid reminderId, CancellationToken cancellationToken)
    {
        var reminder = await dbContext.Reminders.AsNoTracking().SingleOrDefaultAsync(
            entry => entry.TeamId == teamId && entry.Id == reminderId && entry.Status != ReminderStatus.Deleted,
            cancellationToken);
        return reminder is null ? null : ReminderDetails.From(reminder);
    }

    private static string EscapeLikePattern(string text)
    {
        return text.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");
    }

    private sealed class PageRow
    {
        public Guid? ReminderId { get; set; }
        public DateTimeOffset? CreatedAt { get; set; }
        public long TotalCount { get; set; }
    }
}

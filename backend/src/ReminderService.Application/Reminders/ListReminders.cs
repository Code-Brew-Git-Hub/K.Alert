using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Common;
using ReminderService.Application.Teams;

namespace ReminderService.Application.Reminders;

public sealed class ListReminders(
    IReminderReader reminders,
    TeamAccessService teamAccess,
    ITransactionRunner transactions)
{
    public Task<PagedResult<ReminderDetails>> ExecuteAsync(
        Guid teamId,
        Guid currentUserId,
        ListRemindersQuery? query = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedQuery = (query ?? new ListRemindersQuery()).NormalizeAndValidate();
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireMemberAsync(teamId, currentUserId, token);
            return await reminders.ListAsync(teamId, normalizedQuery, token);
        }, cancellationToken);
    }
}

using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Common;
using ReminderService.Application.Teams;

namespace ReminderService.Application.History;

public sealed class ListOccurrences(
    IOccurrenceHistoryReader history,
    TeamAccessService teamAccess,
    ITransactionRunner transactions)
{
    public Task<PagedResult<OccurrenceListItem>> ExecuteAsync(
        Guid teamId,
        Guid currentUserId,
        ListOccurrencesQuery? query = null,
        CancellationToken cancellationToken = default)
    {
        query ??= new ListOccurrencesQuery();
        query.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireMemberAsync(teamId, currentUserId, token);
            return await history.ListAsync(teamId, query, token);
        }, cancellationToken);
    }
}

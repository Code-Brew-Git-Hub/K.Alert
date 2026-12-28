using ReminderService.Application.Abstractions.Persistence;

namespace ReminderService.Application.Teams.Invitations;

public sealed class ListInvitations(
    IInvitationRepository invitations,
    TeamAccessService teamAccess,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task<IReadOnlyList<InvitationDetails>> ExecuteAsync(
        Guid teamId, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync<IReadOnlyList<InvitationDetails>>(async token =>
        {
            await teamAccess.RequireOwnerAsync(teamId, currentUserId, token);
            var entries = await invitations.ListForTeamAsync(teamId, token);
            var now = timeProvider.GetUtcNow();
            return entries.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
                .Select(x => InvitationDetails.From(x, now)).ToArray();
        }, cancellationToken);
    }
}

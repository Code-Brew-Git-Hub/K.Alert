using ReminderService.Application.Abstractions.Persistence;

namespace ReminderService.Application.Teams.Members;

public sealed class ListTeamMembers(
    ITeamMemberReader members,
    TeamAccessService teamAccess,
    ITransactionRunner transactions)
{
    public Task<IReadOnlyList<TeamMemberDetails>> ExecuteAsync(
        Guid teamId, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireMemberAsync(teamId, currentUserId, token);
            return await members.ListAsync(teamId, token);
        }, cancellationToken);
    }
}

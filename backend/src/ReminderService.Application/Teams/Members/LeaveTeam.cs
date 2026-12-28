using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;

namespace ReminderService.Application.Teams.Members;

public sealed class LeaveTeam(
    ITeamMemberRepository members,
    TeamAccessService teamAccess,
    ITransactionRunner transactions)
{
    public Task ExecuteAsync(Guid teamId, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireMemberAsync(teamId, currentUserId, token);
            var member = await members.GetAsync(teamId, currentUserId, token)
                         ?? throw new ApplicationErrorException(ApplicationError.TeamNotFound, "Команда не найдена.");
            await TeamOwnerGuard.EnsureCanRemoveAsync(member, members, token);
            await members.RemoveAsync(member, token);
            return true;
        }, cancellationToken);
    }
}

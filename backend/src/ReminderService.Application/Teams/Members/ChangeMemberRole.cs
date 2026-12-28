using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Teams.Members;

public sealed class ChangeMemberRole(
    ITeamMemberRepository members,
    ITeamMemberReader reader,
    TeamAccessService teamAccess,
    ITransactionRunner transactions)
{
    public Task<TeamMemberDetails> ExecuteAsync(
        ChangeMemberRoleCommand command, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        command.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireOwnerAsync(command.TeamId, currentUserId, token);
            var member = await members.GetAsync(command.TeamId, command.UserId, token)
                         ?? throw new ApplicationErrorException(ApplicationError.TeamMemberNotFound,
                             "Участник не найден.");
            var details = await reader.GetAsync(command.TeamId, command.UserId, token)
                          ?? throw new ApplicationErrorException(ApplicationError.TeamMemberNotFound,
                              "Участник не найден.");
            if (member.Role != command.Role)
            {
                if (command.Role == TeamRole.Member)
                    await TeamOwnerGuard.EnsureCanRemoveAsync(member, members, token);
                token.ThrowIfCancellationRequested();
                member.ChangeRole(command.Role);
            }

            return new TeamMemberDetails(member.UserId, details.DisplayName, member.Role, member.JoinedAt);
        }, cancellationToken);
    }
}

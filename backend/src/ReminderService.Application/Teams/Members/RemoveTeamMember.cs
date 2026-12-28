using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;

namespace ReminderService.Application.Teams.Members;

public sealed class RemoveTeamMember(
    ITeamMemberRepository members,
    TeamAccessService teamAccess,
    ITransactionRunner transactions)
{
    public Task ExecuteAsync(Guid teamId, Guid userId, Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            throw new ApplicationValidationException("userId", "Укажите идентификатор участника.");
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireOwnerAsync(teamId, currentUserId, token);
            if (userId == currentUserId)
                throw new ApplicationErrorException(ApplicationError.UseLeaveEndpoint,
                    "Для самостоятельного выхода используйте действие выхода из команды.");
            var member = await members.GetAsync(teamId, userId, token)
                         ?? throw new ApplicationErrorException(ApplicationError.TeamMemberNotFound,
                             "Участник не найден.");
            await TeamOwnerGuard.EnsureCanRemoveAsync(member, members, token);
            await members.RemoveAsync(member, token);
            return true;
        }, cancellationToken);
    }
}

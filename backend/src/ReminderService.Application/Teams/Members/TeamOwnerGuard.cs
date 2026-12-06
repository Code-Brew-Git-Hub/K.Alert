using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Teams.Members;

internal static class TeamOwnerGuard
{
    // Общая блокировка строки Team удерживается вызывающим сценарием до фиксации.
    internal static async Task EnsureCanRemoveAsync(
        TeamMember member, ITeamMemberRepository members, CancellationToken cancellationToken)
    {
        if (member.Role == TeamRole.Owner
            && await members.CountOwnersAsync(member.TeamId, cancellationToken) <= 1)
            throw new ApplicationErrorException(ApplicationError.LastOwner,
                "В команде должен остаться хотя бы один владелец.");
    }
}

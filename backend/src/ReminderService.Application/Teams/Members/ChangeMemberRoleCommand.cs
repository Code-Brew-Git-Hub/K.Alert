using ReminderService.Application.Errors;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Teams.Members;

public sealed record ChangeMemberRoleCommand(Guid TeamId, Guid UserId, TeamRole Role)
{
    internal void Validate()
    {
        if (TeamId == Guid.Empty)
            throw new ApplicationValidationException("teamId", "Укажите идентификатор команды.");
        if (UserId == Guid.Empty)
            throw new ApplicationValidationException("userId", "Укажите идентификатор участника.");
        if (!Enum.IsDefined(Role))
            throw new ApplicationValidationException("role", "Допустимы Owner и Member.");
    }
}

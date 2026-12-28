using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Teams;

public sealed class TeamAccessService(ITeamRepository teams, ITeamMemberRepository members)
{
    // Вызывается внутри общей транзакции до блокировки ресурсов команды.
    // Изменения состава команды используют ту же блокировку строки Team.
    public async Task RequireMemberAsync(
        Guid teamId, Guid currentUserId, CancellationToken cancellationToken)
    {
        if (teamId == Guid.Empty)
            throw new ApplicationValidationException("teamId", "Идентификатор команды не должен быть пустым.");
        if (currentUserId == Guid.Empty)
            throw new ArgumentException("Требуется идентификатор текущего пользователя.", nameof(currentUserId));

        cancellationToken.ThrowIfCancellationRequested();
        if (!await teams.LockAsync(teamId, cancellationToken)
            || !await members.IsMemberAsync(teamId, currentUserId, cancellationToken))
            throw new ApplicationErrorException(ApplicationError.TeamNotFound, "Команда не найдена.");
    }

    public async Task RequireOwnerAsync(
        Guid teamId, Guid currentUserId, CancellationToken cancellationToken)
    {
        await RequireMemberAsync(teamId, currentUserId, cancellationToken);
        var member = await members.GetAsync(teamId, currentUserId, cancellationToken)
                     ?? throw new ApplicationErrorException(ApplicationError.TeamNotFound, "Команда не найдена.");
        if (member.Role != TeamRole.Owner)
            throw new ApplicationErrorException(ApplicationError.Forbidden, "Действие доступно владельцу команды.");
    }
}

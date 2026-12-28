using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;

namespace ReminderService.Application.Teams;

public sealed class GetTeam(ITeamReader teams)
{
    public async Task<TeamDetails> ExecuteAsync(
        Guid teamId,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (teamId == Guid.Empty)
            throw new ApplicationValidationException("teamId", "Укажите идентификатор команды.");
        if (currentUserId == Guid.Empty)
            throw new ArgumentException("Требуется идентификатор текущего пользователя.", nameof(currentUserId));
        cancellationToken.ThrowIfCancellationRequested();
        return await teams.GetForUserAsync(teamId, currentUserId, cancellationToken)
               ?? throw new ApplicationErrorException(ApplicationError.TeamNotFound, "Команда не найдена.");
    }
}

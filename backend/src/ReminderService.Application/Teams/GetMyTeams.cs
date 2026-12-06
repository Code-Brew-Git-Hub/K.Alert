using ReminderService.Application.Abstractions.Persistence;

namespace ReminderService.Application.Teams;

public sealed class GetMyTeams(ITeamReader teams)
{
    public Task<IReadOnlyList<TeamDetails>> ExecuteAsync(
        Guid currentUserId, CancellationToken cancellationToken = default)
    {
        if (currentUserId == Guid.Empty)
            throw new ArgumentException("Требуется идентификатор текущего пользователя.", nameof(currentUserId));
        cancellationToken.ThrowIfCancellationRequested();
        return teams.ListForUserAsync(currentUserId, cancellationToken);
    }
}

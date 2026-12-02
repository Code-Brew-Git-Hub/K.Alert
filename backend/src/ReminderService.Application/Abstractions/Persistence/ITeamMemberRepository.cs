namespace ReminderService.Application.Abstractions.Persistence;

public interface ITeamMemberRepository
{
    Task<bool> IsMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken);
}

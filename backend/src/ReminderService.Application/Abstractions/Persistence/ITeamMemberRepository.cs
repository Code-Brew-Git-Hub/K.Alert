using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface ITeamMemberRepository
{
    // Добавляет запись в общую транзакцию без самостоятельной фиксации.
    Task AddAsync(TeamMember entity, CancellationToken cancellationToken);

    Task<bool> IsMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken);
}

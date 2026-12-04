using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface ITeamMemberRepository
{
    // Добавляет запись в общую транзакцию без самостоятельной фиксации.
    Task AddAsync(TeamMember entity, CancellationToken cancellationToken);

    // После блокировки строки Team возвращает актуальное отслеживаемое участие.
    Task<TeamMember?> GetAsync(Guid teamId, Guid userId, CancellationToken cancellationToken);

    // Читает текущее число владельцев после получения общей блокировки Team.
    Task<int> CountOwnersAsync(Guid teamId, CancellationToken cancellationToken);

    // Удаляет участие в общей транзакции без самостоятельной фиксации.
    Task RemoveAsync(TeamMember member, CancellationToken cancellationToken);

    Task<bool> IsMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken);
}

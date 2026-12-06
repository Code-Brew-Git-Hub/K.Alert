using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface ITeamRepository
{
    // Добавляет запись в общую транзакцию без самостоятельной фиксации.
    Task AddAsync(Team entity, CancellationToken cancellationToken);

    // Блокировка строки команды удерживается до завершения общей транзакции.
    // Изменения участников и каналов используют ту же блокировку.
    Task<bool> LockAsync(Guid teamId, CancellationToken cancellationToken);
}

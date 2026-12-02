namespace ReminderService.Application.Abstractions.Persistence;

public interface ITeamRepository
{
    // Блокировка строки команды удерживается до завершения общей транзакции.
    // Изменения участников и каналов используют ту же блокировку.
    Task<bool> LockAsync(Guid teamId, CancellationToken cancellationToken);
}

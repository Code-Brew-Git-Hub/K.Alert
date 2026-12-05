using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IUserSessionRepository
{
    // TokenHash уникален. Запись добавляется в общую транзакцию.
    Task AddAsync(UserSession session, CancellationToken cancellationToken);

    Task<UserSession?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    // Возвращает свежую отслеживаемую запись под блокировкой до завершения транзакции.
    Task<UserSession?> FindByTokenHashForUpdateAsync(string tokenHash, CancellationToken cancellationToken);
}

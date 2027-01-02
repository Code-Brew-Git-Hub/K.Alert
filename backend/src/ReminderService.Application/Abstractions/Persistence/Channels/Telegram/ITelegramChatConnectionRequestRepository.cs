using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence.Channels.Telegram;

public interface ITelegramChatConnectionRequestRepository
{
    Task AddAsync(TelegramChatConnectionRequest request, CancellationToken cancellationToken);

    // Свежая отслеживаемая строка под блокировкой до завершения общей транзакции.
    Task<TelegramChatConnectionRequest?> GetForTeamUpdateAsync(
        Guid teamId, Guid requestId, CancellationToken cancellationToken);

    // TokenHash уникален. Поиск и блокировка строки выполняются в общей транзакции.
    Task<TelegramChatConnectionRequest?> GetByTokenHashForUpdateAsync(
        string tokenHash, CancellationToken cancellationToken);
}

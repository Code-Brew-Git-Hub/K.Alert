namespace ReminderService.Application.Abstractions.Persistence;

// Методы используют общую транзакцию. Повторный запуск обрабатывает только оставшиеся записи.
public interface IMaintenanceStore
{
    // Удаляет сеансы с ExpiresAt <= now или с заполненным RevokedAt.
    Task<int> DeleteInactiveSessionsAsync(DateTimeOffset now, CancellationToken cancellationToken);

    // Для завершённых запросов проверяет CompletedAt <= cutoff, для остальных — ExpiresAt <= cutoff.
    // Пропускает запросы, занятые подтверждением: использует тот же ключ блокировки,
    // что ITelegramConfirmationLock, без ожидания. После захвата повторно проверяет срок.
    // Подключённый канал сохраняется.
    Task<int> DeleteOldChatConnectionsAsync(DateTimeOffset cutoff, CancellationToken cancellationToken);

    // Без доставок: CreatedAt срабатывания <= cutoff.
    // С доставками: каждое задание имеет статус Sent с SentAt <= cutoff
    // либо Cancelled с UpdatedAt <= cutoff. При отсутствующей дате завершения запись сохраняется.
    // Проверяет условия и удаляет срабатывание вместе со всеми доставками атомарно,
    // с координацией параллельной обработки доставок. Возвращает число удалённых срабатываний.
    Task<int> DeleteOldDeliveryHistoryAsync(DateTimeOffset cutoff, CancellationToken cancellationToken);
}

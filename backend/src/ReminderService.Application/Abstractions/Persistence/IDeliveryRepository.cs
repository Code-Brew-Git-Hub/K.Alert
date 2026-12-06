using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IDeliveryRepository
{
    // Выбирает доставку указанной команды через Occurrence -> Reminder, блокируя
    // только строку Delivery. Учитывает удалённые напоминания и каналы.
    // Возвращает текущее имя канала, назначение берётся из снимка Delivery.
    // Не фильтрует статус доставки. Блокировка согласована с claim/result.
    Task<DeliveryForManagement?> GetForTeamUpdateAsync(
        Guid teamId, Guid deliveryId, CancellationToken cancellationToken);

    // Возвращает отслеживаемую доставку с блокировкой строки в общей транзакции.
    // Блокировка согласована с выдачей заданий и ручным изменением доставки.
    // Возвращает актуальное состояние независимо от статуса и срока захвата.
    Task<Delivery?> GetForUpdateAsync(Guid deliveryId, CancellationToken cancellationToken);

    // Возвращает до maxCount отслеживаемых доставок со снимками срабатываний.
    // Pending/RetryScheduled: NextAttemptAt <= readyAt. Processing: LeaseUntil <= readyAt.
    // Сортировка ScheduledAt ASC, Delivery.Id ASC. Блокирует только строки доставок
    // (FOR UPDATE OF deliveries SKIP LOCKED) до завершения общей транзакции.
    // Проверяет готовность после получения блокировки. Каждая доставка возвращается один раз.
    // Состояния исходного напоминания и канала не ограничивают выборку.
    Task<IReadOnlyList<DeliveryForClaim>> ListReadyForUpdateAsync(
        DateTimeOffset readyAt, int maxCount, CancellationToken cancellationToken);

    // Добавляет задание в общую транзакцию с уникальностью (OccurrenceId, ChannelId).
    Task AddAsync(Delivery delivery, CancellationToken cancellationToken);
}

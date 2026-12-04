using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IDeliveryRepository
{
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

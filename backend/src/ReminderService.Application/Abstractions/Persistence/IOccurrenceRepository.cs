using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IOccurrenceRepository
{
    // Добавляет срабатывание в общую транзакцию. БД обеспечивает уникальность
    // (ReminderId, ScheduledAt). Исключение откатывает всю операцию планирования.
    Task AddAsync(ReminderOccurrence occurrence, CancellationToken cancellationToken);
}

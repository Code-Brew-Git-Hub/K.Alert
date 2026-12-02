using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IDeliveryRepository
{
    // Добавляет задание в общую транзакцию с уникальностью (OccurrenceId, ChannelId).
    Task AddAsync(Delivery delivery, CancellationToken cancellationToken);
}

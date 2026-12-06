using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface ITelegramChannelConnectionStore
{
    // Вызывается после блокировки Team в общей транзакции. Включает отключённый канал,
    // исключает удалённый. В БД действует уникальность неудалённого Telegram-канала команды по chatId.
    Task<DeliveryChannel?> FindConnectedAsync(Guid teamId, long chatId, CancellationToken cancellationToken);

    Task AddAsync(DeliveryChannel channel, CancellationToken cancellationToken);
}

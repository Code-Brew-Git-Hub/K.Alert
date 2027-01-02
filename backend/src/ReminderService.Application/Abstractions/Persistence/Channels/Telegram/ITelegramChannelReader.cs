using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence.Channels.Telegram;

public interface ITelegramChannelReader
{
    // Вызывается после блокировки Team в общей транзакции. Включает отключённый канал,
    // исключает удалённый. В БД действует уникальность неудалённого Telegram-канала команды по chatId.
    Task<DeliveryChannel?> FindByChatIdAsync(Guid teamId, long chatId, CancellationToken cancellationToken);
}

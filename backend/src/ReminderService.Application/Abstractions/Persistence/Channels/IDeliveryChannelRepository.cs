using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence.Channels;

public interface IDeliveryChannelRepository
{
    Task AddAsync(DeliveryChannel channel, CancellationToken cancellationToken);

    // Только неудалённые каналы указанной команды, включая отключённые.
    // Снимок сортируется по CreatedAt DESC, Id ASC.
    Task<IReadOnlyList<DeliveryChannel>> ListForTeamAsync(Guid teamId, CancellationToken cancellationToken);

    Task<DeliveryChannel?> GetForTeamAsync(Guid teamId, Guid channelId, CancellationToken cancellationToken);

    // Вызывается после блокировки Team в общей транзакции. Возвращает актуальную
    // отслеживаемую запись под блокировкой до завершения транзакции.
    // Фильтрует TeamId; удалённые исключаются, кроме повторного DELETE.
    Task<DeliveryChannel?> GetForTeamUpdateAsync(
        Guid teamId, Guid channelId, CancellationToken cancellationToken, bool includeDeleted = false);

    // Снимок включённых неудалённых каналов команды на момент выборки.
    // Один канал возвращается один раз, последующие изменения не меняют этот список.
    Task<IReadOnlyList<DeliveryChannel>> ListActiveAsync(Guid teamId, CancellationToken cancellationToken);

    // Учитываются только включённые каналы без DeletedAt.
    Task<bool> HasActiveAsync(Guid teamId, CancellationToken cancellationToken);
}

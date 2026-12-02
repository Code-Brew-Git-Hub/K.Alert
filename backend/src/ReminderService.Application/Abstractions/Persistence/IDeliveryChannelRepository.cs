using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IDeliveryChannelRepository
{
    // Снимок включённых неудалённых каналов команды на момент выборки.
    // Один канал возвращается один раз, последующие изменения не меняют этот список.
    Task<IReadOnlyList<DeliveryChannel>> ListActiveAsync(Guid teamId, CancellationToken cancellationToken);

    // Учитываются только включённые каналы без DeletedAt.
    Task<bool> HasActiveAsync(Guid teamId, CancellationToken cancellationToken);
}

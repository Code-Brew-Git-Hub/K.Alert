using ReminderService.Application.Channels;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IDeliveryChannelReader
{
    // Только неудалённые каналы указанной команды, включая отключённые.
    // Снимок сортируется по CreatedAt DESC, Id ASC. Settings и секреты не возвращаются.
    Task<IReadOnlyList<ChannelDetails>> ListForTeamAsync(Guid teamId, CancellationToken cancellationToken);

    Task<ChannelDetails?> GetForTeamAsync(Guid teamId, Guid channelId, CancellationToken cancellationToken);
}

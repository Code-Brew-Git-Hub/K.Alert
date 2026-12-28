using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Infrastructure.Persistence.Configurations;

namespace ReminderService.Infrastructure.Persistence.Channels;

internal sealed class TelegramChannelConnectionStore(ReminderServiceDbContext dbContext)
    : ITelegramChannelConnectionStore
{
    public Task<DeliveryChannel?> FindConnectedAsync(Guid teamId, long chatId, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        return dbContext.DeliveryChannels.SingleOrDefaultAsync(channel =>
                channel.TeamId == teamId && channel.Type == ChannelType.Telegram && channel.DeletedAt == null
                && EF.Property<long?>(channel, DeliveryChannelConfiguration.TelegramChatId) == chatId,
            cancellationToken);
    }

    public async Task AddAsync(DeliveryChannel channel, CancellationToken cancellationToken)
    {
        await dbContext.DeliveryChannels.AddAsync(channel, cancellationToken);
    }
}

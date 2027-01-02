using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence.Channels.Telegram;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Infrastructure.Persistence.Configurations;

namespace ReminderService.Infrastructure.Persistence.Channels.Telegram;

internal sealed class TelegramChannelReader(ReminderServiceDbContext dbContext)
    : ITelegramChannelReader
{
    public Task<DeliveryChannel?> FindByChatIdAsync(Guid teamId, long chatId, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        return dbContext.DeliveryChannels.SingleOrDefaultAsync(channel =>
                channel.TeamId == teamId && channel.Type == ChannelType.Telegram && channel.DeletedAt == null
                && EF.Property<long?>(channel, DeliveryChannelConfiguration.TelegramChatId) == chatId,
            cancellationToken);
    }
}

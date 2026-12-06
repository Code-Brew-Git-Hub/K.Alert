using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Channels;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Channels;

internal sealed class DeliveryChannelReader(ReminderServiceDbContext dbContext) : IDeliveryChannelReader
{
    public async Task<IReadOnlyList<ChannelDetails>> ListForTeamAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await ForTeam(teamId)
            .OrderByDescending(channel => channel.CreatedAt)
            .ThenBy(channel => channel.Id)
            .Select(channel => ChannelDetails.From(channel))
            .ToListAsync(cancellationToken);
    }

    public Task<ChannelDetails?> GetForTeamAsync(Guid teamId, Guid channelId, CancellationToken cancellationToken)
    {
        return ForTeam(teamId)
            .Where(channel => channel.Id == channelId)
            .Select(channel => ChannelDetails.From(channel))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<DeliveryChannel> ForTeam(Guid teamId)
    {
        return dbContext.DeliveryChannels.AsNoTracking()
            .Where(channel => channel.TeamId == teamId && channel.DeletedAt == null);
    }
}

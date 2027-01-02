using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Channels;

internal sealed class DeliveryChannelRepository(ReminderServiceDbContext dbContext) : IDeliveryChannelRepository
{
    public async Task AddAsync(DeliveryChannel channel, CancellationToken cancellationToken)
    {
        await dbContext.DeliveryChannels.AddAsync(channel, cancellationToken);
    }

    public async Task<IReadOnlyList<DeliveryChannel>> ListForTeamAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await ForTeam(teamId)
            .OrderByDescending(channel => channel.CreatedAt)
            .ThenBy(channel => channel.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<DeliveryChannel?> GetForTeamAsync(Guid teamId, Guid channelId, CancellationToken cancellationToken)
    {
        return ForTeam(teamId)
            .SingleOrDefaultAsync(channel => channel.Id == channelId, cancellationToken);
    }

    public async Task<DeliveryChannel?> GetForTeamUpdateAsync(
        Guid teamId, Guid channelId, CancellationToken cancellationToken, bool includeDeleted = false)
    {
        dbContext.RequireTransaction();
        var rows = await dbContext.DeliveryChannels
            .FromSql($"""
                      SELECT * FROM delivery_channels
                      WHERE team_id = {teamId} AND id = {channelId} AND ({includeDeleted} OR deleted_at IS NULL)
                      FOR UPDATE
                      """)
            .ToListAsync(cancellationToken);
        return rows.SingleOrDefault();
    }

    public async Task<IReadOnlyList<DeliveryChannel>> ListActiveAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await ActiveForTeam(teamId).ToListAsync(cancellationToken);
    }

    public Task<bool> HasActiveAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return ActiveForTeam(teamId).AnyAsync(cancellationToken);
    }

    private IQueryable<DeliveryChannel> ForTeam(Guid teamId)
    {
        return dbContext.DeliveryChannels.AsNoTracking()
            .Where(channel => channel.TeamId == teamId && channel.DeletedAt == null);
    }

    private IQueryable<DeliveryChannel> ActiveForTeam(Guid teamId)
    {
        return ForTeam(teamId).Where(channel => channel.IsEnabled);
    }
}

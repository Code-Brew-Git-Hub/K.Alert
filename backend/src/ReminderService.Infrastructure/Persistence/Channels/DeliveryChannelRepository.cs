using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Channels;

internal sealed class DeliveryChannelRepository(ReminderServiceDbContext dbContext) : IDeliveryChannelRepository
{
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
        return await ActiveForTeam(teamId).AsNoTracking().ToListAsync(cancellationToken);
    }

    public Task<bool> HasActiveAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return ActiveForTeam(teamId).AnyAsync(cancellationToken);
    }

    private IQueryable<DeliveryChannel> ActiveForTeam(Guid teamId)
    {
        return dbContext.DeliveryChannels.Where(channel =>
            channel.TeamId == teamId && channel.IsEnabled && channel.DeletedAt == null);
    }
}

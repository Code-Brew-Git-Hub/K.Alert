using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Application.Teams;

namespace ReminderService.Application.Channels;

public sealed class DeleteChannel(
    IDeliveryChannelRepository channels,
    TeamAccessService teamAccess,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task ExecuteAsync(
        Guid teamId, Guid channelId, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        ChannelValidation.ValidateId(channelId);
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireOwnerAsync(teamId, currentUserId, token);
            var channel = await channels.GetForTeamUpdateAsync(teamId, channelId, token, true)
                          ?? throw ChannelValidation.NotFound();
            token.ThrowIfCancellationRequested();
            if (!channel.DeletedAt.HasValue)
                channel.Delete(timeProvider.GetUtcNow());
            return true;
        }, cancellationToken);
    }
}

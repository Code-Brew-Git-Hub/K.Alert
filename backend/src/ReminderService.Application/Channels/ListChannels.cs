using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Application.Teams;

namespace ReminderService.Application.Channels;

public sealed class ListChannels(
    IDeliveryChannelRepository channels,
    TeamAccessService teamAccess,
    ITransactionRunner transactions)
{
    public Task<IReadOnlyList<ChannelDetails>> ExecuteAsync(
        Guid teamId, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync<IReadOnlyList<ChannelDetails>>(async token =>
        {
            await teamAccess.RequireMemberAsync(teamId, currentUserId, token);
            var result = await channels.ListForTeamAsync(teamId, token);
            return result.Select(ChannelDetails.From).ToArray();
        }, cancellationToken);
    }
}

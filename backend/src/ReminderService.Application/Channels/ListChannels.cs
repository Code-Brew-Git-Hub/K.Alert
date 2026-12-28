using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Teams;

namespace ReminderService.Application.Channels;

public sealed class ListChannels(
    IDeliveryChannelReader channels,
    TeamAccessService teamAccess,
    ITransactionRunner transactions)
{
    public Task<IReadOnlyList<ChannelDetails>> ExecuteAsync(
        Guid teamId, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireMemberAsync(teamId, currentUserId, token);
            return await channels.ListForTeamAsync(teamId, token);
        }, cancellationToken);
    }
}

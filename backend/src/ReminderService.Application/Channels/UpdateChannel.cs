using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Application.Teams;

namespace ReminderService.Application.Channels;

public sealed class UpdateChannel(
    IDeliveryChannelRepository channels,
    TeamAccessService teamAccess,
    ITransactionRunner transactions)
{
    public Task<ChannelDetails> ExecuteAsync(
        UpdateChannelCommand command, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        command.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireOwnerAsync(command.TeamId, currentUserId, token);
            var channel = await channels.GetForTeamUpdateAsync(command.TeamId, command.ChannelId, token)
                          ?? throw ChannelValidation.NotFound();
            token.ThrowIfCancellationRequested();
            if (command.Name.IsSpecified)
                channel.Rename(command.Name.Value!);
            if (command.IsEnabled.IsSpecified)
            {
                if (command.IsEnabled.Value == true) channel.Enable();
                else channel.Disable();
            }

            return ChannelDetails.From(channel);
        }, cancellationToken);
    }
}

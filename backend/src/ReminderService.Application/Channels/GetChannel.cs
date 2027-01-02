using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;

namespace ReminderService.Application.Channels;

public sealed class GetChannel(
    IDeliveryChannelRepository channels,
    TeamAccessService teamAccess,
    ITransactionRunner transactions)
{
    public Task<ChannelDetails> ExecuteAsync(
        Guid teamId, Guid channelId, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        ChannelValidation.ValidateId(channelId);
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireMemberAsync(teamId, currentUserId, token);
            var channel = await channels.GetForTeamAsync(teamId, channelId, token)
                          ?? throw ChannelValidation.NotFound();
            return ChannelDetails.From(channel);
        }, cancellationToken);
    }
}

internal static class ChannelValidation
{
    internal static void ValidateId(Guid channelId)
    {
        if (channelId == Guid.Empty)
            throw new ApplicationValidationException("channelId", "Укажите идентификатор канала.");
    }

    internal static ApplicationErrorException NotFound()
    {
        return new ApplicationErrorException(ApplicationError.ChannelNotFound, "Канал не найден.");
    }
}

using System.Globalization;
using System.Text.Json;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Application.Abstractions.Persistence.Channels.Telegram;
using ReminderService.Application.Abstractions.Telegram;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Channels.Telegram;

public sealed class ConfirmChatConnection(
    ITelegramChatConnectionRequestRepository requests,
    ITelegramChannelReader telegramChannels,
    IDeliveryChannelRepository channels,
    ITeamRepository teams,
    TeamAccessService teamAccess,
    ITransactionRunner transactions,
    ITelegramConfirmationLock confirmationLock,
    ITelegramConnectionProbe probe,
    TimeProvider timeProvider)
{
    public Task<Guid> ExecuteAsync(
        Guid teamId, Guid requestId, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        ChatConnectionAccess.ValidateIds(teamId, requestId);
        cancellationToken.ThrowIfCancellationRequested();

        return confirmationLock.RunAsync(requestId, async ct =>
        {
            var state = await transactions.RunAsync(async token =>
            {
                await teamAccess.RequireOwnerAsync(teamId, currentUserId, token);
                var request = await requests.GetForTeamUpdateAsync(teamId, requestId, token)
                              ?? throw ChatConnectionAccess.NotFound();
                ChatConnectionAccess.RequireInitiator(request, currentUserId);
                return (request.ChannelId, request.ChatId, request.ExpiresAt);
            }, ct);

            if (state.ChannelId is Guid channelId)
                return channelId;

            ct.ThrowIfCancellationRequested();
            var probeStartedAt = timeProvider.GetUtcNow();
            if (probeStartedAt >= state.ExpiresAt)
                throw new ApplicationErrorException(ApplicationError.ConnectionRequestExpired,
                    "Срок действия запроса подключения истёк.");
            if (state.ChatId is not long chatId)
                throw new ApplicationErrorException(ApplicationError.ChatNotSelected, "Выберите группу в Telegram.");

            var result = await probe.SendTestMessageAsync(chatId, ct);
            EnsureSent(result);

            return await transactions.RunAsync(async token =>
            {
                if (!await teams.LockAsync(teamId, token))
                    throw new ApplicationErrorException(ApplicationError.TeamNotFound, "Команда не найдена.");
                var request = await requests.GetForTeamUpdateAsync(teamId, requestId, token)
                              ?? throw ChatConnectionAccess.NotFound();

                var channel = await telegramChannels.FindByChatIdAsync(teamId, chatId, token);
                var completedAt = timeProvider.GetUtcNow();
                if (channel is null)
                {
                    var settings = JsonSerializer.Serialize(new
                        { chatId = chatId.ToString(CultureInfo.InvariantCulture) });
                    channel = new DeliveryChannel(Guid.NewGuid(), teamId, request.ChatTitle!, ChannelType.Telegram,
                        settings, completedAt);
                    await channels.AddAsync(channel, token);
                }

                request.Complete(channel.Id, completedAt);
                return channel.Id;
            }, ct);
        }, cancellationToken);
    }

    private static void EnsureSent(TelegramProbeResult result)
    {
        switch (result)
        {
            case TelegramProbeResult.Sent:
                return;
            case TelegramProbeResult.ChatUnavailable:
                throw new ApplicationErrorException(ApplicationError.TelegramChatUnavailable,
                    "Бот не может отправить сообщение в выбранную группу.");
            case TelegramProbeResult.TemporarilyUnavailable:
                throw new ApplicationErrorException(ApplicationError.TelegramTemporarilyUnavailable,
                    "Telegram временно недоступен. Повторите попытку.");
            default:
                throw new ArgumentOutOfRangeException(nameof(result));
        }
    }
}

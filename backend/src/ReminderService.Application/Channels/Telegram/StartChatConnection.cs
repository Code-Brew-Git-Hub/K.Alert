using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels.Telegram;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Application.Teams;
using ReminderService.Domain.Entities;

namespace ReminderService.Application.Channels.Telegram;

public sealed class StartChatConnection(
    ITelegramChatConnectionRequestRepository requests,
    TeamAccessService teamAccess,
    ITransactionRunner transactions,
    ISecretTokenService tokens,
    TelegramConnectionOptions options,
    TimeProvider timeProvider)
{
    public Task<StartedChatConnection> ExecuteAsync(
        Guid teamId, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async ct =>
        {
            await teamAccess.RequireOwnerAsync(teamId, currentUserId, ct);
            var secret = tokens.GenerateToken();
            SecretTokenFormat.Validate(secret);
            var request = new TelegramChatConnectionRequest(
                Guid.NewGuid(), teamId, currentUserId, tokens.HashToken(secret), timeProvider.GetUtcNow());
            await requests.AddAsync(request, ct);
            return new StartedChatConnection(request.Id, $"https://t.me/{options.BotUsername}?startgroup={secret}",
                request.CreatedAt, request.ExpiresAt, ChatConnectionStatus.WaitingForChat);
        }, cancellationToken);
    }
}

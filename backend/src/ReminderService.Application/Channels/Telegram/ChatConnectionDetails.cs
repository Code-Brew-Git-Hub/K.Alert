using System.Globalization;
using ReminderService.Domain.Entities;

namespace ReminderService.Application.Channels.Telegram;

public enum ChatConnectionStatus
{
    WaitingForChat,
    WaitingForConfirmation,
    Completed,
    Expired
}

public sealed record StartedChatConnection(
    Guid Id,
    string ConnectUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    ChatConnectionStatus Status);

public sealed record ChatConnectionDetails(
    Guid Id,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    ChatConnectionStatus Status,
    string? ChatId,
    string? ChatTitle,
    DateTimeOffset? CompletedAt,
    Guid? ChannelId)
{
    internal static ChatConnectionDetails From(TelegramChatConnectionRequest request, DateTimeOffset now)
    {
        var status = request.CompletedAt.HasValue ? ChatConnectionStatus.Completed
            : now >= request.ExpiresAt ? ChatConnectionStatus.Expired
            : request.ChatId.HasValue ? ChatConnectionStatus.WaitingForConfirmation
            : ChatConnectionStatus.WaitingForChat;
        return new ChatConnectionDetails(request.Id, request.CreatedAt, request.ExpiresAt, status,
            request.ChatId?.ToString(CultureInfo.InvariantCulture), request.ChatTitle,
            request.CompletedAt, request.ChannelId);
    }
}

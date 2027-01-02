using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels.Telegram;
using ReminderService.Application.Abstractions.Security;

namespace ReminderService.Application.Channels.Telegram;

// Вызывается API после проверки подлинности вебхука.
public sealed class SelectTelegramChat(
    ITelegramChatConnectionRequestRepository requests,
    ITransactionRunner transactions,
    ISecretTokenService tokens,
    TelegramConnectionOptions options,
    TimeProvider timeProvider)
{
    public Task ExecuteAsync(
        long chatId, string? chatType, string? chatTitle, string? messageText,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (chatType is not ("group" or "supergroup") || chatId >= 0
                                                      || string.IsNullOrWhiteSpace(chatTitle) ||
                                                      string.IsNullOrWhiteSpace(messageText))
            return Task.CompletedTask;

        var parts = messageText.Split((char[]?)null, 3, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !parts[0].Equals($"/start@{options.BotUsername}", StringComparison.OrdinalIgnoreCase))
            return Task.CompletedTask;

        if (!SecretTokenFormat.IsValid(parts[1]))
            return Task.CompletedTask;

        var tokenHash = tokens.HashToken(parts[1]);
        return transactions.RunAsync(async ct =>
        {
            var request = await requests.GetByTokenHashForUpdateAsync(tokenHash, ct);
            request?.SelectChat(chatId, chatTitle, timeProvider.GetUtcNow());
            return true;
        }, cancellationToken);
    }
}

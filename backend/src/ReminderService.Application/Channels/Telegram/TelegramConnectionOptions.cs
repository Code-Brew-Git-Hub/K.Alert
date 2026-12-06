namespace ReminderService.Application.Channels.Telegram;

public sealed class TelegramConnectionOptions
{
    public TelegramConnectionOptions(string botUsername)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(botUsername);
        if (botUsername.Any(c => c is not (>= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_')))
            throw new ArgumentException("Укажите имя Telegram-бота без @.", nameof(botUsername));

        BotUsername = botUsername;
    }

    public string BotUsername { get; }
}

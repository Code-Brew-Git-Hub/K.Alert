namespace ReminderService.Application.Abstractions.Telegram;

public interface ITelegramConnectionProbe
{
    // Отправляет тестовое сообщение с ограниченным временем ожидания.
    // Классифицирует известные ошибки Telegram, отмену вызывающего кода пробрасывает.
    Task<TelegramProbeResult> SendTestMessageAsync(long chatId, CancellationToken cancellationToken);
}

public enum TelegramProbeResult
{
    Sent,
    ChatUnavailable,
    TemporarilyUnavailable
}

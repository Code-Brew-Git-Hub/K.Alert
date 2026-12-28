using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using ReminderService.Contracts;

namespace ReminderService.DeliveryWorker;

internal sealed class TelegramSender(
    IHttpClientFactory clients,
    IOptions<TelegramOptions> telegram,
    TimeProvider clock,
    ILogger<TelegramSender> logger)
{
    public async Task<DeliveryResultRequest> SendAsync(ClaimedDeliveryItem item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (item.ChannelType != "Telegram" || item.TitleSnapshot is null || item.TextSnapshot is null
            || !long.TryParse(item.Destination?.ChatId, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture,
                out var chatId) || chatId == 0)
            throw new InvalidDataException("Invalid Telegram delivery snapshot.");

        using var client = clients.CreateClient(DependencyInjection.TelegramClientName);
        var botToken = Uri.EscapeDataString(telegram.Value.BotToken).Replace("%3A", ":", StringComparison.Ordinal);
        var message = new { chat_id = chatId, text = $"{item.TitleSnapshot}\n\n{item.TextSnapshot}" };
        try
        {
            using var response =
                await client.PostAsJsonAsync($"./bot{botToken}/sendMessage", message, cancellationToken);
            if ((int)response.StatusCode >= 500)
                return TemporaryFailure(item.ClaimToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return AuthorizationFailure(item);

            var reply = await response.Content.ReadFromJsonAsync<TelegramResponse>(cancellationToken);
            if (response.IsSuccessStatusCode && reply?.Ok == true)
            {
                var sentAt = clock.GetUtcNow().UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
                var messageId = reply.Result?.MessageId?.ToString(CultureInfo.InvariantCulture);
                return new DeliveryResultRequest(item.ClaimToken, "Sent", sentAt, messageId, null, null);
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests || reply?.ErrorCode == 429)
            {
                var delay = reply?.Parameters?.RetryAfter;
                return new DeliveryResultRequest(item.ClaimToken, "RetryableFailure", null, null,
                    new DeliveryError("telegram_rate_limited", "Telegram ограничил частоту отправки сообщений"),
                    delay > 0 ? delay : null);
            }

            if (reply?.ErrorCode == 401)
                return AuthorizationFailure(item);

            if (reply?.Ok == false && (reply.ErrorCode == 403
                                       || (reply.ErrorCode == 400 && IsChatUnavailable(reply.Description))))
                return new DeliveryResultRequest(item.ClaimToken, "Blocked", null, null,
                    new DeliveryError("telegram_chat_unavailable", "Бот не может отправлять сообщения в чат"), null);

            return TemporaryFailure(item.ClaimToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new DeliveryResultRequest(item.ClaimToken, "RetryableFailure", null, null,
                new DeliveryError("telegram_timeout", "Истекло время ожидания ответа Telegram"), null);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException)
        {
            // The request URI contains the bot token. Never log the exception or the Telegram response.
            logger.LogWarning("Telegram request for delivery {DeliveryId} failed ({ErrorType}).",
                item.DeliveryId, exception.GetType().Name);
            return TemporaryFailure(item.ClaimToken);
        }
    }

    private DeliveryResultRequest AuthorizationFailure(ClaimedDeliveryItem item)
    {
        logger.LogError("Telegram rejected bot authorization for delivery {DeliveryId}.", item.DeliveryId);
        return new DeliveryResultRequest(item.ClaimToken, "RetryableFailure", null, null,
            new DeliveryError("telegram_unauthorized", "Telegram отклонил авторизацию бота"), null);
    }

    private static DeliveryResultRequest TemporaryFailure(Guid claimToken)
    {
        return new DeliveryResultRequest(claimToken, "RetryableFailure", null, null,
            new DeliveryError("telegram_temporarily_unavailable", "Telegram временно недоступен"), null);
    }

    private static bool IsChatUnavailable(string? description)
    {
        return description is not null && (description.Contains("chat not found", StringComparison.OrdinalIgnoreCase)
                                           || description.Contains("not enough rights",
                                               StringComparison.OrdinalIgnoreCase)
                                           || description.Contains("CHAT_WRITE_FORBIDDEN",
                                               StringComparison.OrdinalIgnoreCase)
                                           || description.Contains("group chat was upgraded",
                                               StringComparison.OrdinalIgnoreCase));
    }

    private sealed record TelegramResponse(
        bool Ok,
        TelegramMessage? Result,
        [property: JsonPropertyName("error_code")]
        int? ErrorCode,
        string? Description,
        ResponseParameters? Parameters);

    private sealed record TelegramMessage(
        [property: JsonPropertyName("message_id")]
        long? MessageId);

    private sealed record ResponseParameters(
        [property: JsonPropertyName("retry_after")]
        int? RetryAfter);
}

using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using ReminderService.Application.Abstractions.Telegram;

namespace ReminderService.Api.Channels;

internal sealed class TelegramConnectionProbe(
    HttpClient client,
    IConfiguration configuration,
    ILogger<TelegramConnectionProbe> logger)
    : ITelegramConnectionProbe
{
    public async Task<TelegramProbeResult> SendTestMessageAsync(long chatId, CancellationToken cancellationToken)
    {
        var token = configuration["Telegram:BotToken"];
        if (string.IsNullOrWhiteSpace(token))
        {
            logger.LogError("Telegram bot token is not configured.");
            return TelegramProbeResult.TemporarilyUnavailable;
        }

        try
        {
            var botPath = Uri.EscapeDataString(token).Replace("%3A", ":", StringComparison.Ordinal);
            using var response = await client.PostAsJsonAsync($"/bot{botPath}/sendMessage",
                new { chat_id = chatId, text = "K.Alert: тестовое сообщение для проверки канала." }, cancellationToken);
            if (response.StatusCode is HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500)
                return TelegramProbeResult.TemporarilyUnavailable;

            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            var result =
                await JsonSerializer.DeserializeAsync<TelegramResponse>(body, cancellationToken: cancellationToken);
            if (response.IsSuccessStatusCode && result?.Ok == true)
                return TelegramProbeResult.Sent;
            if (result?.Ok == false && (result.ErrorCode == 403
                                        || (result.ErrorCode == 400 && IsChatUnavailable(result.Description))))
                return TelegramProbeResult.ChatUnavailable;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or IOException
                                          || (exception is OperationCanceledException &&
                                              !cancellationToken.IsCancellationRequested))
        {
            // Telegram credentials are part of the outbound URI. Keep exception details out of the logs.
            logger.LogWarning("Telegram test message failed ({ErrorType}).", exception.GetType().Name);
        }

        return TelegramProbeResult.TemporarilyUnavailable;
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
        [property: JsonPropertyName("ok")] bool Ok,
        [property: JsonPropertyName("error_code")]
        int? ErrorCode,
        [property: JsonPropertyName("description")]
        string? Description);
}

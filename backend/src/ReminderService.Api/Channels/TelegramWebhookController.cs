using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReminderService.Api.Http;
using ReminderService.Application.Channels.Telegram;

namespace ReminderService.Api.Channels;

[ApiController]
[AllowAnonymous]
[Route("api/v1/webhooks/telegram")]
public sealed class TelegramWebhookController(
    IConfiguration configuration,
    ILogger<TelegramWebhookController> logger) : ControllerBase
{
    private const string SecretHeader = "X-Telegram-Bot-Api-Secret-Token";

    [HttpPost]
    [RequestSizeLimit(256 * 1024)]
    public async Task<IActionResult> Receive(CancellationToken cancellationToken)
    {
        var expected = configuration["Telegram:WebhookSecret"];
        if (string.IsNullOrWhiteSpace(expected))
        {
            logger.LogError("Telegram webhook secret is not configured.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        if (!Request.Headers.TryGetValue(SecretHeader, out var supplied) || supplied.Count != 1
                                                                         || !CryptographicOperations.FixedTimeEquals(
                                                                             Encoding.UTF8.GetBytes(supplied[0] ?? ""),
                                                                             Encoding.UTF8.GetBytes(expected)))
            return Unauthorized();

        if (!Request.HasJsonContentType())
            return InvalidUpdate();

        TelegramUpdate? update;
        try
        {
            update = await Request.ReadFromJsonAsync<TelegramUpdate>(cancellationToken);
        }
        catch (JsonException)
        {
            return InvalidUpdate();
        }

        if (update is null)
            return InvalidUpdate();
        if (update.Message is not { Chat: { } chat } message)
            return NoContent();

        try
        {
            var selectChat = HttpContext.RequestServices.GetRequiredService<SelectTelegramChat>();
            await selectChat.ExecuteAsync(chat.Id, chat.Type, chat.Title, message.Text, cancellationToken);
            return NoContent();
        }
        catch (Exception exception) when (exception is DbException or DbUpdateException or TimeoutException
                                          || exception is InvalidOperationException { InnerException: DbException })
        {
            logger.LogWarning("Telegram chat selection could not be saved for request {TraceId} ({ErrorType}).",
                HttpContext.TraceIdentifier, exception.GetType().Name);
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    private IActionResult InvalidUpdate()
    {
        return ApiResponse.Validation(HttpContext,
            new Dictionary<string, string[]> { ["body"] = ["Передайте корректное событие Telegram в JSON."] });
    }

    private sealed record TelegramUpdate(TelegramMessage? Message);

    private sealed record TelegramMessage(TelegramChat? Chat, string? Text);

    private sealed record TelegramChat(long Id, string? Type, string? Title);
}

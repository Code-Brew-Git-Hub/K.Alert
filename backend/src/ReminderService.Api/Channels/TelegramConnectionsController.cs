using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReminderService.Api.Auth;
using ReminderService.Api.Http;
using ReminderService.Application.Auth;
using ReminderService.Application.Channels.Telegram;

namespace ReminderService.Api.Channels;

[ApiController]
[Authorize]
[Route("api/v1/teams/{teamId}/telegram-chat-connection-requests")]
[ServiceFilter(typeof(ValidateCsrfFilter))]
public sealed class TelegramConnectionsController(StartChatConnection start, GetChatConnection get)
    : ControllerBase
{
    private Guid CurrentUserId => HttpContext.Features.Get<UserDetails>()!.Id;

    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Start(Guid teamId, CancellationToken cancellationToken)
    {
        var connection = await start.ExecuteAsync(teamId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, new
        {
            connection.Id,
            connection.ConnectUrl,
            CreatedAt = ApiTimestamp.ToUtc(connection.CreatedAt),
            ExpiresAt = ApiTimestamp.ToUtc(connection.ExpiresAt),
            Status = connection.Status.ToString()
        }, StatusCodes.Status201Created);
    }

    [HttpGet("{requestId}")]
    public async Task<IActionResult> Get(Guid teamId, Guid requestId, CancellationToken cancellationToken)
    {
        var connection = await get.ExecuteAsync(teamId, requestId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, new
        {
            connection.Id,
            CreatedAt = ApiTimestamp.ToUtc(connection.CreatedAt),
            ExpiresAt = ApiTimestamp.ToUtc(connection.ExpiresAt),
            Status = connection.Status.ToString(),
            connection.ChatId,
            connection.ChatTitle,
            CompletedAt = connection.CompletedAt?.UtcDateTime,
            connection.ChannelId
        });
    }

    [HttpPost("{requestId}/confirm")]
    public async Task<IActionResult> Confirm(Guid teamId, Guid requestId,
        [FromServices] ConfirmChatConnection confirm, CancellationToken cancellationToken)
    {
        var channelId = await confirm.ExecuteAsync(teamId, requestId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, new { channelId });
    }
}

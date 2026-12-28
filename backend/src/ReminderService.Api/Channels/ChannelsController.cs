using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReminderService.Api.Auth;
using ReminderService.Api.Http;
using ReminderService.Application.Auth;
using ReminderService.Application.Channels;
using ReminderService.Application.Common;

namespace ReminderService.Api.Channels;

[ApiController]
[Authorize]
[Route("api/v1/teams/{teamId}/channels")]
[ServiceFilter(typeof(ValidateCsrfFilter))]
public sealed class ChannelsController(
    ListChannels listChannels,
    GetChannel getChannel,
    UpdateChannel updateChannel,
    DeleteChannel deleteChannel)
    : ControllerBase
{
    private Guid CurrentUserId => HttpContext.Features.Get<UserDetails>()!.Id;

    [HttpGet]
    public async Task<IActionResult> List(Guid teamId, CancellationToken cancellationToken)
    {
        var channels = await listChannels.ExecuteAsync(teamId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, new { items = channels.Select(ToResponse).ToArray() });
    }

    [HttpGet("{channelId}")]
    public async Task<IActionResult> Get(Guid teamId, Guid channelId, CancellationToken cancellationToken)
    {
        var channel = await getChannel.ExecuteAsync(teamId, channelId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, ToResponse(channel));
    }

    [HttpPatch("{channelId}")]
    public async Task<IActionResult> Update(Guid teamId, Guid channelId, UpdateChannelRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateChannelCommand(teamId, channelId, request.NameField, request.IsEnabledField);
        var channel = await updateChannel.ExecuteAsync(command, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, ToResponse(channel));
    }

    [HttpDelete("{channelId}")]
    public async Task<IActionResult> Delete(Guid teamId, Guid channelId, CancellationToken cancellationToken)
    {
        await deleteChannel.ExecuteAsync(teamId, channelId, CurrentUserId, cancellationToken);
        return NoContent();
    }

    private static ChannelResponse ToResponse(ChannelDetails channel)
    {
        return new ChannelResponse(channel.Id, channel.Name, channel.Type.ToString(), channel.ChatId, channel.IsEnabled,
            ApiTimestamp.ToUtc(channel.CreatedAt));
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed class UpdateChannelRequest
    {
        public string? Name
        {
            get => NameField.Value;
            init => NameField = new OptionalField<string>(value);
        }

        public bool? IsEnabled
        {
            get => IsEnabledField.Value;
            init => IsEnabledField = new OptionalField<bool?>(value);
        }

        internal OptionalField<string> NameField { get; private set; }

        internal OptionalField<bool?> IsEnabledField { get; private set; }
    }

    private sealed record ChannelResponse(
        Guid Id,
        string Name,
        string Type,
        string ChatId,
        bool IsEnabled,
        DateTime CreatedAt);
}

using System.Text.Json;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Channels;

public sealed record ChannelDetails(
    Guid Id,
    string Name,
    ChannelType Type,
    string ChatId,
    bool IsEnabled,
    DateTimeOffset CreatedAt)
{
    public static ChannelDetails From(DeliveryChannel channel)
    {
        using var settings = JsonDocument.Parse(channel.Settings);
        return new ChannelDetails(channel.Id, channel.Name, channel.Type,
            settings.RootElement.GetProperty("chatId").GetString()!, channel.IsEnabled, channel.CreatedAt);
    }
}

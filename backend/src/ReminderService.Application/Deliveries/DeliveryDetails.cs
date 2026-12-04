using System.Text.Json;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Deliveries;

public sealed record DeliveryDetails(
    Guid Id,
    Guid ChannelId,
    string ChannelName,
    ChannelType ChannelType,
    string ChatId,
    DeliveryStatus Status,
    int AttemptCount,
    DateTimeOffset? NextAttemptAt,
    DateTimeOffset? SentAt,
    string? LastError,
    string? ExternalMessageId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static DeliveryDetails From(Delivery delivery, string channelName)
    {
        // Назначение уже проверено доменной моделью и фиксируется при создании задания.
        using var destination = JsonDocument.Parse(delivery.DestinationSnapshot);
        var chatId = destination.RootElement.GetProperty("chatId").GetString()!;
        return new DeliveryDetails(
            delivery.Id, delivery.ChannelId, channelName, delivery.ChannelTypeSnapshot,
            chatId, delivery.Status, delivery.AttemptCount, delivery.NextAttemptAt,
            delivery.SentAt, delivery.LastError, delivery.ExternalMessageId,
            delivery.CreatedAt, delivery.UpdatedAt);
    }
}

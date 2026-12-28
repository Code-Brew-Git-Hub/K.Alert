using ReminderService.Api.Http;
using ReminderService.Application.Deliveries;

namespace ReminderService.Api.Deliveries;

internal sealed record DeliveryResponse(
    Guid Id,
    Guid ChannelId,
    string ChannelName,
    string ChannelType,
    string ChatId,
    string Status,
    int AttemptCount,
    DateTime? NextAttemptAt,
    DateTime? SentAt,
    string? LastError,
    string? ExternalMessageId,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static DeliveryResponse From(DeliveryDetails delivery)
    {
        return new DeliveryResponse(delivery.Id, delivery.ChannelId, delivery.ChannelName,
            delivery.ChannelType.ToString(),
            delivery.ChatId,
            delivery.Status.ToString(), delivery.AttemptCount,
            delivery.NextAttemptAt is { } next ? ApiTimestamp.ToUtc(next) : null, delivery.SentAt?.UtcDateTime,
            delivery.LastError, delivery.ExternalMessageId, ApiTimestamp.ToUtc(delivery.CreatedAt),
            ApiTimestamp.ToUtc(delivery.UpdatedAt));
    }
}

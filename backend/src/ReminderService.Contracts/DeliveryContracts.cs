using System.Text.Json.Serialization;

namespace ReminderService.Contracts;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ClaimDeliveriesRequest
{
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int MaxCount { get; init; } = 1;
}

public sealed record ClaimedDeliveryBatch(IReadOnlyList<ClaimedDeliveryItem> Items);

public sealed record ClaimedDeliveryItem(
    Guid DeliveryId,
    Guid OccurrenceId,
    DateTime ScheduledAt,
    string ChannelType,
    DeliveryDestination Destination,
    string TitleSnapshot,
    string TextSnapshot,
    int AttemptCount,
    Guid ClaimToken,
    DateTime LeaseUntil);

public sealed record DeliveryDestination([property: JsonPropertyName("chatId")] string ChatId);

public sealed record ApiEnvelope<T>(
    T? Data,
    string? Code,
    string? Message,
    IReadOnlyDictionary<string, string[]> Errors,
    string TraceId);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DeliveryResultRequest(
    Guid ClaimToken,
    string? Outcome,
    string? SentAt,
    string? ExternalMessageId,
    DeliveryError? Error,
    [property: JsonNumberHandling(JsonNumberHandling.Strict)]
    int? RetryAfterSeconds);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DeliveryError(string? Code, string? Message);

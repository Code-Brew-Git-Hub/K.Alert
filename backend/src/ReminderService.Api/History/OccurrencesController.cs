using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReminderService.Api.Deliveries;
using ReminderService.Api.Http;
using ReminderService.Application.Auth;
using ReminderService.Application.Errors;
using ReminderService.Application.History;

namespace ReminderService.Api.History;

[ApiController]
[Authorize]
[Route("api/v1/teams/{teamId}/occurrences")]
public sealed class OccurrencesController(ListOccurrences list, GetOccurrenceDetails get) : ControllerBase
{
    private static readonly string[] UtcFormats = ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"];

    private Guid CurrentUserId => HttpContext.Features.Get<UserDetails>()!.Id;

    [HttpGet]
    public async Task<IActionResult> List(Guid teamId, CancellationToken cancellationToken, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, [FromQuery] Guid? reminderId = null)
    {
        if (reminderId is null && Request.Query.ContainsKey("reminderId"))
            throw new ApplicationValidationException("reminderId", "Укажите идентификатор напоминания.");

        var query = new ListOccurrencesQuery(page, pageSize, reminderId,
            ReadUtcBound("scheduledFrom"), ReadUtcBound("scheduledTo"));
        var result = await list.ExecuteAsync(teamId, CurrentUserId, query, cancellationToken);
        return ApiResponse.Page(HttpContext, result, OccurrenceResponse.From);
    }

    [HttpGet("{occurrenceId}")]
    public async Task<IActionResult> Get(Guid teamId, Guid occurrenceId, CancellationToken cancellationToken)
    {
        var occurrence = await get.ExecuteAsync(teamId, occurrenceId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, OccurrenceResponse.From(occurrence) with
        {
            Deliveries = occurrence.Deliveries.Select(DeliveryResponse.From).ToArray()
        });
    }

    private DateTimeOffset? ReadUtcBound(string field)
    {
        if (!Request.Query.TryGetValue(field, out var values))
            return null;
        if (values.Count != 1 || !DateTimeOffset.TryParseExact(values[0], UtcFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var value))
            throw new ApplicationValidationException(field, "Укажите дату и время ISO 8601 в UTC с суффиксом Z.");
        return value;
    }

    private sealed record OccurrenceResponse(Guid Id, Guid ReminderId, DateTime ScheduledAt, string TitleSnapshot,
        string TextSnapshot, DateTime CreatedAt, DeliverySummary DeliverySummary, bool IsFullyDelivered, bool IsSkipped)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<DeliveryResponse>? Deliveries { get; init; }

        public static OccurrenceResponse From(OccurrenceListItem occurrence) =>
            new(occurrence.Id, occurrence.ReminderId, ApiTimestamp.ToUtc(occurrence.ScheduledAt),
                occurrence.TitleSnapshot, occurrence.TextSnapshot, ApiTimestamp.ToUtc(occurrence.CreatedAt),
                occurrence.DeliverySummary, occurrence.IsFullyDelivered, occurrence.IsSkipped);
    }
}

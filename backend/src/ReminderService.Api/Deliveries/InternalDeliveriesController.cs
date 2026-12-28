using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using ReminderService.Api.Auth;
using ReminderService.Api.Http;
using ReminderService.Application.Deliveries;
using ReminderService.Application.Errors;
using ReminderService.Contracts;

namespace ReminderService.Api.Deliveries;

[ApiController]
[DeliveryWorkerOnly]
[Route("api/internal/v1/deliveries")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalDeliveriesController(ClaimDeliveries claim, ReportDeliveryResult report) : ControllerBase
{
    [HttpPost("claim")]
    public async Task<IActionResult> Claim(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)]
        ClaimDeliveriesRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null && HttpContext.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true)
            throw new ApplicationValidationException("body", "Передайте JSON-объект.");

        var jobs = await claim.ExecuteAsync(request?.MaxCount ?? 1, cancellationToken);
        var items = jobs.Select(job => new ClaimedDeliveryItem(job.DeliveryId, job.OccurrenceId,
                ApiTimestamp.ToUtc(job.ScheduledAt), job.ChannelType.ToString(),
                JsonSerializer.Deserialize<DeliveryDestination>(job.Destination)
                ?? throw new InvalidOperationException("Delivery destination is missing."),
                job.TitleSnapshot, job.TextSnapshot, job.AttemptCount, job.ClaimToken,
                ApiTimestamp.ToUtc(job.LeaseUntil)))
            .ToArray();
        return ApiResponse.Success(HttpContext, new ClaimedDeliveryBatch(items));
    }

    [HttpPost("{deliveryId}/result")]
    public async Task<IActionResult> Result(Guid deliveryId, DeliveryResultRequest request,
        CancellationToken cancellationToken)
    {
        var outcome = request.Outcome switch
        {
            nameof(DeliveryOutcome.Sent) => DeliveryOutcome.Sent,
            nameof(DeliveryOutcome.RetryableFailure) => DeliveryOutcome.RetryableFailure,
            nameof(DeliveryOutcome.Blocked) => DeliveryOutcome.Blocked,
            _ => throw new ApplicationValidationException("outcome", "Допустимы Sent, RetryableFailure и Blocked.")
        };
        DateTimeOffset? sentAt = null;
        if (request.SentAt is not null)
        {
            if (!ApiTimestamp.TryParseUtc(request.SentAt, out var value))
                throw new ApplicationValidationException("sentAt",
                    "Укажите дату и время ISO 8601 в UTC с суффиксом Z.");
            sentAt = value;
        }

        var error = request.Error is { } failure
            ? new DeliveryFailure(failure.Code ?? "", failure.Message ?? "")
            : null;
        await report.ExecuteAsync(new ReportDeliveryResultCommand(deliveryId, request.ClaimToken, outcome, sentAt,
            request.ExternalMessageId, error, request.RetryAfterSeconds), cancellationToken);
        return NoContent();
    }
}

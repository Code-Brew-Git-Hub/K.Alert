using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReminderService.Api.Auth;
using ReminderService.Api.Http;
using ReminderService.Application.Auth;
using ReminderService.Application.Deliveries;

namespace ReminderService.Api.Deliveries;

[ApiController]
[Authorize]
[Route("api/v1/teams/{teamId}/deliveries/{deliveryId}")]
[ServiceFilter(typeof(ValidateCsrfFilter))]
public sealed class DeliveriesController(ResumeBlockedDelivery resume, CancelBlockedDelivery cancel) : ControllerBase
{
    private Guid CurrentUserId => HttpContext.Features.Get<UserDetails>()!.Id;

    [HttpPost("resume")]
    public async Task<IActionResult> Resume(Guid teamId, Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await resume.ExecuteAsync(teamId, deliveryId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, DeliveryResponse.From(delivery));
    }

    [HttpPost("cancel")]
    public async Task<IActionResult> Cancel(Guid teamId, Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await cancel.ExecuteAsync(teamId, deliveryId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, DeliveryResponse.From(delivery));
    }
}

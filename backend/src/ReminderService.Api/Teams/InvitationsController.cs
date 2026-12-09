using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReminderService.Api.Auth;
using ReminderService.Api.Http;
using ReminderService.Application.Auth;
using ReminderService.Application.Teams.Invitations;

namespace ReminderService.Api.Teams;

[ApiController]
[Route("api/v1/invitations/{token}")]
[ServiceFilter(typeof(ValidateCsrfFilter))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InvitationsController(PreviewInvitation previewInvitation, AcceptInvitation acceptInvitation)
    : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Preview(string token, CancellationToken cancellationToken)
    {
        var invitation = await previewInvitation.ExecuteAsync(token, cancellationToken);
        return ApiResponse.Success(HttpContext, new
        {
            invitation.TeamName,
            ExpiresAt = ApiTimestamp.ToUtc(invitation.ExpiresAt),
            Status = invitation.Status.ToString()
        });
    }

    [HttpPost("accept")]
    [Authorize]
    public async Task<IActionResult> Accept(string token, CancellationToken cancellationToken)
    {
        var user = HttpContext.Features.Get<UserDetails>()!;
        var team = await acceptInvitation.ExecuteAsync(token, user.Id, cancellationToken);
        return ApiResponse.Success(HttpContext, TeamResponse.From(team));
    }
}

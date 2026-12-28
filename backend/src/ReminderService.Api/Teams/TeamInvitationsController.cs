using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReminderService.Api.Auth;
using ReminderService.Api.Http;
using ReminderService.Application.Auth;
using ReminderService.Application.Teams.Invitations;

namespace ReminderService.Api.Teams;

[ApiController]
[Authorize]
[Route("api/v1/teams/{teamId}/invitations")]
[ServiceFilter(typeof(ValidateCsrfFilter))]
public sealed class TeamInvitationsController(
    CreateInvitation createInvitation,
    ListInvitations listInvitations,
    RevokeInvitation revokeInvitation)
    : ControllerBase
{
    private Guid CurrentUserId => HttpContext.Features.Get<UserDetails>()!.Id;

    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Create(Guid teamId, CancellationToken cancellationToken)
    {
        var invitation = await createInvitation.ExecuteAsync(teamId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, new
        {
            invitation.Id,
            invitation.InviteUrl,
            CreatedAt = ApiTimestamp.ToUtc(invitation.CreatedAt),
            ExpiresAt = ApiTimestamp.ToUtc(invitation.ExpiresAt),
            Status = invitation.Status.ToString()
        }, StatusCodes.Status201Created);
    }

    [HttpGet]
    public async Task<IActionResult> List(Guid teamId, CancellationToken cancellationToken)
    {
        var invitations = await listInvitations.ExecuteAsync(teamId, CurrentUserId, cancellationToken);
        var items = invitations.Select(invitation => new
        {
            invitation.Id,
            invitation.CreatedByUserId,
            CreatedAt = ApiTimestamp.ToUtc(invitation.CreatedAt),
            ExpiresAt = ApiTimestamp.ToUtc(invitation.ExpiresAt),
            invitation.AcceptedByUserId,
            AcceptedAt = invitation.AcceptedAt?.UtcDateTime,
            RevokedAt = invitation.RevokedAt?.UtcDateTime,
            Status = invitation.Status.ToString()
        }).ToArray();
        return ApiResponse.Success(HttpContext, new { items });
    }

    [HttpDelete("{invitationId}")]
    public async Task<IActionResult> Revoke(Guid teamId, Guid invitationId, CancellationToken cancellationToken)
    {
        await revokeInvitation.ExecuteAsync(teamId, invitationId, CurrentUserId, cancellationToken);
        return NoContent();
    }
}

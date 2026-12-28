using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReminderService.Api.Auth;
using ReminderService.Api.Http;
using ReminderService.Application.Auth;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams.Members;
using ReminderService.Domain.Enums;

namespace ReminderService.Api.Teams;

[ApiController]
[Authorize]
[Route("api/v1/teams/{teamId}")]
[ServiceFilter(typeof(ValidateCsrfFilter))]
public sealed class TeamMembersController(
    ListTeamMembers listMembers,
    ChangeMemberRole changeRole,
    RemoveTeamMember removeMember,
    LeaveTeam leaveTeam)
    : ControllerBase
{
    private Guid CurrentUserId => HttpContext.Features.Get<UserDetails>()!.Id;

    [HttpGet("members")]
    public async Task<IActionResult> List(Guid teamId, CancellationToken cancellationToken)
    {
        var members = await listMembers.ExecuteAsync(teamId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, new { items = members.Select(ToResponse).ToArray() });
    }

    [HttpPatch("members/{userId}")]
    public async Task<IActionResult> ChangeRole(Guid teamId, Guid userId, ChangeRoleRequest request,
        CancellationToken cancellationToken)
    {
        var role = request.Role switch
        {
            nameof(TeamRole.Owner) => TeamRole.Owner,
            nameof(TeamRole.Member) => TeamRole.Member,
            _ => throw new ApplicationValidationException("role", "Допустимы Owner и Member.")
        };
        var member = await changeRole.ExecuteAsync(new ChangeMemberRoleCommand(teamId, userId, role),
            CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, ToResponse(member));
    }

    [HttpDelete("members/{userId}")]
    public async Task<IActionResult> Remove(Guid teamId, Guid userId, CancellationToken cancellationToken)
    {
        await removeMember.ExecuteAsync(teamId, userId, CurrentUserId, cancellationToken);
        return NoContent();
    }

    [HttpPost("leave")]
    public async Task<IActionResult> Leave(Guid teamId, CancellationToken cancellationToken)
    {
        await leaveTeam.ExecuteAsync(teamId, CurrentUserId, cancellationToken);
        return NoContent();
    }

    private static MemberResponse ToResponse(TeamMemberDetails member)
    {
        return new MemberResponse(member.UserId, member.DisplayName, member.Role.ToString(),
            ApiTimestamp.ToUtc(member.JoinedAt));
    }

    public sealed record ChangeRoleRequest(string? Role);

    private sealed record MemberResponse(Guid UserId, string DisplayName, string Role, DateTime JoinedAt);
}

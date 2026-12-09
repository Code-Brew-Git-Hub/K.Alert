using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReminderService.Api.Auth;
using ReminderService.Api.Http;
using ReminderService.Application.Auth;
using ReminderService.Application.Teams;

namespace ReminderService.Api.Teams;

[ApiController]
[Authorize]
[Route("api/v1/teams")]
[ServiceFilter(typeof(ValidateCsrfFilter))]
public sealed class TeamsController(CreateTeam createTeam, GetMyTeams getMyTeams, GetTeam getTeam) : ControllerBase
{
    private Guid CurrentUserId => HttpContext.Features.Get<UserDetails>()!.Id;

    [HttpPost]
    public async Task<IActionResult> Create(CreateTeamRequest request, CancellationToken cancellationToken)
    {
        var team = await createTeam.ExecuteAsync(new CreateTeamCommand(request.Name ?? string.Empty),
            CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, ToResponse(team), StatusCodes.Status201Created);
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var teams = await getMyTeams.ExecuteAsync(CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, new { items = teams.Select(ToResponse).ToArray() });
    }

    [HttpGet("{teamId}")]
    public async Task<IActionResult> Get(Guid teamId, CancellationToken cancellationToken)
    {
        var team = await getTeam.ExecuteAsync(teamId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, ToResponse(team));
    }

    private static TeamResponse ToResponse(TeamDetails team)
    {
        // PostgreSQL persists timestamps at microsecond precision.
        var utc = team.CreatedAt.UtcDateTime;
        var createdAt = utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerMicrosecond));
        return new TeamResponse(team.Id, team.Name, createdAt, team.CurrentUserRole.ToString());
    }

    public sealed record CreateTeamRequest(string? Name);

    private sealed record TeamResponse(Guid Id, string Name, DateTime CreatedAt, string CurrentUserRole);
}

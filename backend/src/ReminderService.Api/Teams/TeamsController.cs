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
        return ApiResponse.Success(HttpContext, TeamResponse.From(team), StatusCodes.Status201Created);
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var teams = await getMyTeams.ExecuteAsync(CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, new { items = teams.Select(TeamResponse.From).ToArray() });
    }

    [HttpGet("{teamId}")]
    public async Task<IActionResult> Get(Guid teamId, CancellationToken cancellationToken)
    {
        var team = await getTeam.ExecuteAsync(teamId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, TeamResponse.From(team));
    }

    public sealed record CreateTeamRequest(string? Name);
}

using ReminderService.Api.Http;
using ReminderService.Application.Teams;

namespace ReminderService.Api.Teams;

internal sealed record TeamResponse(Guid Id, string Name, DateTime CreatedAt, string CurrentUserRole)
{
    public static TeamResponse From(TeamDetails team) =>
        new(team.Id, team.Name, ApiTimestamp.ToUtc(team.CreatedAt), team.CurrentUserRole.ToString());
}

using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Teams;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Teams;

internal sealed class TeamReader(ReminderServiceDbContext dbContext) : ITeamReader
{
    public async Task<IReadOnlyList<TeamDetails>> ListForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await ReadTeams(dbContext.TeamMembers.Where(member => member.UserId == userId))
            .ToListAsync(cancellationToken);
    }

    public Task<TeamDetails?> GetForUserAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
    {
        return ReadTeams(dbContext.TeamMembers.Where(member => member.TeamId == teamId && member.UserId == userId))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<TeamDetails> ReadTeams(IQueryable<TeamMember> memberships)
    {
        return from member in memberships
               join team in dbContext.Teams on member.TeamId equals team.Id
               orderby team.CreatedAt descending, team.Id
               select new TeamDetails(team.Id, team.Name, team.CreatedAt, member.Role);
    }
}

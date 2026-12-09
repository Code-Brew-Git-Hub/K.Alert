using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Teams.Members;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Teams;

internal sealed class TeamMemberReader(ReminderServiceDbContext dbContext) : ITeamMemberReader
{
    public async Task<IReadOnlyList<TeamMemberDetails>> ListAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await ReadMembers(dbContext.TeamMembers.Where(member => member.TeamId == teamId))
            .ToListAsync(cancellationToken);
    }

    public Task<TeamMemberDetails?> GetAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
    {
        return ReadMembers(dbContext.TeamMembers.Where(member => member.TeamId == teamId && member.UserId == userId))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<TeamMemberDetails> ReadMembers(IQueryable<TeamMember> memberships)
    {
        return from member in memberships
               join user in dbContext.Users on member.UserId equals user.Id
               orderby member.JoinedAt, member.UserId
               select new TeamMemberDetails(member.UserId, user.DisplayName, member.Role, member.JoinedAt);
    }
}

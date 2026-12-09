using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.Infrastructure.Persistence.Teams;

internal sealed class TeamMemberRepository(ReminderServiceDbContext dbContext) : ITeamMemberRepository
{
    public async Task AddAsync(TeamMember entity, CancellationToken cancellationToken)
    {
        await dbContext.TeamMembers.AddAsync(entity, cancellationToken);
    }

    public Task<TeamMember?> GetAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
    {
        return dbContext.TeamMembers.SingleOrDefaultAsync(
            member => member.TeamId == teamId && member.UserId == userId, cancellationToken);
    }

    public Task<int> CountOwnersAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return dbContext.TeamMembers.CountAsync(
            member => member.TeamId == teamId && member.Role == TeamRole.Owner, cancellationToken);
    }

    public Task RemoveAsync(TeamMember member, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        dbContext.TeamMembers.Remove(member);
        return Task.CompletedTask;
    }

    public Task<bool> IsMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
    {
        return dbContext.TeamMembers.AnyAsync(
            member => member.TeamId == teamId && member.UserId == userId, cancellationToken);
    }
}

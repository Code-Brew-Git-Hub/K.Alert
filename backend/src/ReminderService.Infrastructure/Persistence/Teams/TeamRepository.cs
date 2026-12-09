using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Teams;

internal sealed class TeamRepository(ReminderServiceDbContext dbContext) : ITeamRepository
{
    public async Task AddAsync(Team entity, CancellationToken cancellationToken)
    {
        await dbContext.Teams.AddAsync(entity, cancellationToken);
    }

    public async Task<bool> LockAsync(Guid teamId, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        var rows = await dbContext.Database
            .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM teams WHERE id = {teamId} FOR UPDATE")
            .ToListAsync(cancellationToken);
        return rows.Count != 0;
    }
}

using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Teams;

internal sealed class InvitationRepository(ReminderServiceDbContext dbContext) : IInvitationRepository
{
    public async Task AddAsync(TeamInvitation invitation, CancellationToken cancellationToken)
    {
        await dbContext.TeamInvitations.AddAsync(invitation, cancellationToken);
    }

    public async Task<IReadOnlyList<TeamInvitation>> ListForTeamAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await dbContext.TeamInvitations.AsNoTracking()
            .Where(invitation => invitation.TeamId == teamId)
            .ToListAsync(cancellationToken);
    }

    public Task<InvitationWithTeam?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        var query =
            from invitation in dbContext.TeamInvitations.AsNoTracking()
            join team in dbContext.Teams.AsNoTracking() on invitation.TeamId equals team.Id
            where invitation.TokenHash == tokenHash
            select new InvitationWithTeam(invitation, team);

        return query.SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<InvitationWithTeam?> GetForTeamUpdateAsync(
        Guid teamId, Guid invitationId, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        var rows = await dbContext.TeamInvitations
            .FromSql($"SELECT * FROM team_invitations WHERE team_id = {teamId} AND id = {invitationId} FOR UPDATE")
            .ToListAsync(cancellationToken);
        var invitation = rows.SingleOrDefault();
        if (invitation is null)
            return null;

        var team = await dbContext.Teams.AsNoTracking().SingleAsync(team => team.Id == teamId, cancellationToken);
        return new InvitationWithTeam(invitation, team);
    }
}

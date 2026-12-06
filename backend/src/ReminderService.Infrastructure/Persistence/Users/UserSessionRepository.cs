using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Users;

internal sealed class UserSessionRepository(ReminderServiceDbContext dbContext) : IUserSessionRepository
{
    public async Task AddAsync(UserSession session, CancellationToken cancellationToken)
    {
        await dbContext.UserSessions.AddAsync(session, cancellationToken);
    }

    public Task<UserSession?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        return dbContext.UserSessions.AsNoTracking()
            .SingleOrDefaultAsync(session => session.TokenHash == tokenHash, cancellationToken);
    }

    public async Task<UserSession?> FindByTokenHashForUpdateAsync(string tokenHash, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        var rows = await dbContext.UserSessions
            .FromSql($"SELECT * FROM user_sessions WHERE token_hash = {tokenHash} FOR UPDATE")
            .ToListAsync(cancellationToken);
        return rows.SingleOrDefault();
    }
}

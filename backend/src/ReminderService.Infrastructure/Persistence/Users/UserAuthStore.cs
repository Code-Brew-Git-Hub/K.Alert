using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Auth;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Users;

internal sealed class UserAuthStore(ReminderServiceDbContext dbContext) : IUserAuthStore
{
    public async Task AddAsync(User user, UserAccount account, CancellationToken cancellationToken)
    {
        await dbContext.Users.AddAsync(user, cancellationToken);
        await dbContext.UserAccounts.AddAsync(account, cancellationToken);
    }

    public Task<UserCredentials?> FindCredentialsAsync(string email, CancellationToken cancellationToken)
    {
        var query =
            from account in dbContext.UserAccounts
            join user in dbContext.Users on account.UserId equals user.Id
            where account.Email == email
            select new UserCredentials(new UserDetails(user.Id, user.DisplayName, account.Email), account.PasswordHash);

        return query.SingleOrDefaultAsync(cancellationToken);
    }

    public Task<UserDetails?> GetProfileAsync(Guid userId, CancellationToken cancellationToken)
    {
        var query =
            from user in dbContext.Users
            join account in dbContext.UserAccounts on user.Id equals account.UserId
            where user.Id == userId
            select new UserDetails(user.Id, user.DisplayName, account.Email);

        return query.SingleOrDefaultAsync(cancellationToken);
    }
}

using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Application.Errors;

namespace ReminderService.Application.Auth;

public sealed class GetCurrentUser(
    IUserSessionRepository sessions,
    IUserAuthStore users,
    ISecretTokenService tokens,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task<UserDetails> ExecuteAsync(string? sessionToken, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (sessionToken is null || !SecretTokenFormat.IsValid(sessionToken))
            throw Unauthorized();

        return transactions.RunAsync(async ct =>
        {
            var session = await sessions.FindByTokenHashAsync(tokens.HashToken(sessionToken), ct);
            if (session is null || !session.IsActive(timeProvider.GetUtcNow()))
                throw Unauthorized();

            return await users.GetProfileAsync(session.UserId, ct) ?? throw Unauthorized();
        }, cancellationToken);
    }

    private static ApplicationErrorException Unauthorized()
    {
        return new ApplicationErrorException(ApplicationError.Unauthorized, "Требуется действующий сеанс.");
    }
}

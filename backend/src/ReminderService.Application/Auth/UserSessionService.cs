using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Domain.Entities;

namespace ReminderService.Application.Auth;

public sealed class UserSessionService(
    IUserSessionRepository sessions,
    ISecretTokenService tokens,
    TimeProvider timeProvider)
{
    // Вызывается внутри общей транзакции регистрации или входа.
    internal async Task<AuthenticatedUser> ReplaceAsync(
        UserDetails user, string? previousToken, CancellationToken cancellationToken)
    {
        await RevokeAsync(previousToken, cancellationToken);
        var token = tokens.GenerateToken();
        SecretTokenFormat.Validate(token);
        var session = new UserSession(Guid.NewGuid(), user.Id, tokens.HashToken(token), timeProvider.GetUtcNow());
        await sessions.AddAsync(session, cancellationToken);
        return new AuthenticatedUser(user, token, session.ExpiresAt);
    }

    internal async Task RevokeAsync(string? token, CancellationToken cancellationToken)
    {
        if (token is null || !SecretTokenFormat.IsValid(token))
            return;

        var session = await sessions.FindByTokenHashForUpdateAsync(tokens.HashToken(token), cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (session?.IsActive(now) == true)
            session.Revoke(now);
    }
}

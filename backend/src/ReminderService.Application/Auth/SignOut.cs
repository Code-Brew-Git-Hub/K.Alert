using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Security;

namespace ReminderService.Application.Auth;

public sealed class SignOut(UserSessionService sessions, ITransactionRunner transactions)
{
    public Task ExecuteAsync(string? sessionToken, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (sessionToken is null || !SecretTokenFormat.IsValid(sessionToken))
            return Task.CompletedTask;

        return transactions.RunAsync(async ct =>
        {
            await sessions.RevokeAsync(sessionToken, ct);
            return true;
        }, cancellationToken);
    }
}

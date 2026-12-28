using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Application.Errors;

namespace ReminderService.Application.Auth;

public sealed class SignIn(
    IUserAuthStore users,
    IPasswordHasher passwords,
    UserSessionService sessions,
    ITransactionRunner transactions)
{
    public async Task<AuthenticatedUser> ExecuteAsync(
        string? email, string? password, string? previousSessionToken = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalizedEmail = AuthInput.Email(email);
        var normalizedPassword = AuthInput.Password(password);
        var credentials = await transactions.RunAsync(
            ct => users.FindCredentialsAsync(normalizedEmail, ct), cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        var validPassword = passwords.Verify(normalizedPassword, credentials?.PasswordHash);
        if (!validPassword || credentials is null)
            throw new ApplicationErrorException(ApplicationError.InvalidCredentials, "Неверный email или пароль.");

        return await transactions.RunAsync(
            ct => sessions.ReplaceAsync(credentials.User, previousSessionToken, ct), cancellationToken);
    }
}

using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Application.Errors;
using ReminderService.Domain.Entities;

namespace ReminderService.Application.Auth;

public sealed class RegisterUser(
    IUserAuthStore users,
    IPasswordHasher passwords,
    UserSessionService sessions,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task<AuthenticatedUser> ExecuteAsync(
        string? displayName, string? email, string? password, string? previousSessionToken = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalizedEmail = AuthInput.Email(email);
        var normalizedPassword = AuthInput.Password(password);

        User user;
        try
        {
            user = new User(Guid.NewGuid(), displayName!, timeProvider.GetUtcNow());
        }
        catch (ArgumentException exception) when (exception.ParamName == nameof(displayName))
        {
            throw new ApplicationValidationException("displayName",
                "Укажите имя от 1 до 100 символов без переносов строк и управляющих символов.");
        }

        var account = new UserAccount(user.Id, normalizedEmail, passwords.Hash(normalizedPassword));
        var details = new UserDetails(user.Id, user.DisplayName, account.Email);
        return transactions.RunAsync(async ct =>
        {
            await users.AddAsync(user, account, ct);
            return await sessions.ReplaceAsync(details, previousSessionToken, ct);
        }, cancellationToken);
    }
}

using System.Net.Mail;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Entities;

public class UserAccount
{
    public UserAccount(
        Guid userId,
        string email,
        string passwordHash)
    {
        ValidateUserId(userId);
        ValidateEmail(email);
        ValidatePasswordHash(passwordHash);

        UserId = userId;
        Email = email.Trim();
        PasswordHash = passwordHash;
    }

    public Guid UserId { get; private set; }
    public string Email { get; private set; }
    public string PasswordHash { get; private set; }

    private static void ValidateEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new DomainValidationException(
                DomainValidationError.InvalidEmail,
                "Email не должен быть пустым.");

        var normalizedEmail = email.Trim();

        if (normalizedEmail.Length > 254)
            throw new DomainValidationException(
                DomainValidationError.InvalidEmail,
                "Email не должен быть длиннее 254 символов.");

        if (normalizedEmail.Any(char.IsControl)
            || !MailAddress.TryCreate(normalizedEmail, out var address)
            || address.DisplayName.Length != 0
            || !string.Equals(
                address.Address,
                normalizedEmail,
                StringComparison.Ordinal))
            throw new DomainValidationException(
                DomainValidationError.InvalidEmail,
                "Укажите один корректный email без отображаемого имени.");
    }

    private static void ValidateUserId(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор пользователя не должен быть пустым.",
                nameof(userId));
    }

    private static void ValidatePasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException(
                "Хеш пароля не должен быть пустым.",
                nameof(passwordHash));
    }
}

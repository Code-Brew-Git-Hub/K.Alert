using System.Net.Mail;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Entities;

public class UserAccount
{
    private const int MaxEmailLength = 254;

    public UserAccount(
        Guid userId,
        string email,
        string passwordHash)
    {
        DomainValidator.ValidateId(userId, "Идентификатор пользователя");
        var normalizedEmail = ValidateAndNormalizeEmail(email);
        ValidatePasswordHash(passwordHash);

        UserId = userId;
        Email = normalizedEmail;
        PasswordHash = passwordHash;
    }

    public Guid UserId { get; private set; }
    public string Email { get; private set; }
    public string PasswordHash { get; private set; }

    private static string ValidateAndNormalizeEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new DomainValidationException(
                DomainValidationError.InvalidEmail,
                "Email не должен быть пустым.");

        var normalizedEmail = email.Trim();

        if (normalizedEmail.Length > MaxEmailLength)
            throw new DomainValidationException(
                DomainValidationError.InvalidEmail,
                $"Email не должен быть длиннее {MaxEmailLength} символов.");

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

        return normalizedEmail;
    }

    private static void ValidatePasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException(
                "Хеш пароля не должен быть пустым.",
                nameof(passwordHash));
    }
}

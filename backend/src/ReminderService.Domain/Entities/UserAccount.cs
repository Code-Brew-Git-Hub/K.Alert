using System.Net.Mail;

namespace ReminderService.Domain.Entities;

public class UserAccount
{
    public UserAccount(
        Guid userId,
        string email,
        string passwordHash)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор пользователя не должен быть пустым.",
                nameof(userId));

        ValidateEmail(email);

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException(
                "Хеш пароля не должен быть пустым.",
                nameof(passwordHash));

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
            throw new ArgumentException(
                "Email не должен быть пустым.",
                nameof(email));

        var normalizedEmail = email.Trim();

        if (normalizedEmail.Length > 254)
            throw new ArgumentException(
                "Email не должен быть длиннее 254 символов.",
                nameof(email));

        if (normalizedEmail.Any(char.IsControl)
            || !MailAddress.TryCreate(normalizedEmail, out var address)
            || address.DisplayName.Length != 0
            || !string.Equals(
                address.Address,
                normalizedEmail,
                StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Укажите один корректный email без отображаемого имени.",
                nameof(email));
        }
    }
}

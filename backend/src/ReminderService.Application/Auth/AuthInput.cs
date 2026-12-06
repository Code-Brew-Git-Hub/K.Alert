using System.Net.Mail;
using ReminderService.Application.Errors;

namespace ReminderService.Application.Auth;

internal static class AuthInput
{
    internal static string Email(string? value)
    {
        var email = value?.Trim();
        if (string.IsNullOrEmpty(email) || email.Length > 254 || email.Any(char.IsControl)
            || !MailAddress.TryCreate(email, out var address) || address.DisplayName.Length != 0
            || !string.Equals(email, address.Address, StringComparison.Ordinal))
            throw new ApplicationValidationException("email", "Укажите один корректный email без отображаемого имени.");

        return email;
    }

    internal static string Password(string? value)
    {
        var password = value?.Trim();
        if (password is null || password.Length is < 8 or > 128)
            throw new ApplicationValidationException("password", "Пароль должен содержать от 8 до 128 символов.");

        return password;
    }
}

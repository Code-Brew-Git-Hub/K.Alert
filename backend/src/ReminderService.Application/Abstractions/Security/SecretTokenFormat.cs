using ReminderService.Application.Errors;

namespace ReminderService.Application.Abstractions.Security;

internal static class SecretTokenFormat
{
    internal static void Validate(string token)
    {
        if (!IsValid(token))
            throw new ApplicationValidationException("token", "Некорректный формат секретного токена.");
    }

    internal static bool IsValid(string token)
    {
        if (token is null || token.Length != 43 || token.Any(c =>
                !(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-')))
            return false;

        Span<byte> bytes = stackalloc byte[32];
        return Convert.TryFromBase64String(token.Replace('-', '+').Replace('_', '/') + "=", bytes, out var written)
               && written == 32;
    }
}

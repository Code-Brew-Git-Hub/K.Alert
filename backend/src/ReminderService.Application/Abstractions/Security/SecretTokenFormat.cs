using ReminderService.Application.Errors;

namespace ReminderService.Application.Abstractions.Security;

internal static class SecretTokenFormat
{
    internal static void Validate(string token)
    {
        if (token is null || token.Length != 43 || token.Any(c =>
                !(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-')))
            throw new ApplicationValidationException("token", "Некорректный формат секретного токена.");
        Span<byte> bytes = stackalloc byte[32];
        if (!Convert.TryFromBase64String(token.Replace('-', '+').Replace('_', '/') + "=", bytes, out var written)
            || written != 32)
            throw new ApplicationValidationException("token", "Некорректный формат секретного токена.");
    }
}

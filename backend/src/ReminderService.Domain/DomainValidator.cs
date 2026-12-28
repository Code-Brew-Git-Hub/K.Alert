using System.Runtime.CompilerServices;

namespace ReminderService.Domain;

internal static class DomainValidator
{
    internal static void ValidateId(
        Guid value,
        string description = "Идентификатор",
        [CallerArgumentExpression(nameof(value))]
        string? parameterName = null)
    {
        if (value == Guid.Empty)
            throw new ArgumentException($"{description} не должен быть пустым.", parameterName);
    }

    internal static void ValidateTokenHash(string tokenHash)
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new ArgumentException("Хеш токена не должен быть пустым.", nameof(tokenHash));
    }

    internal static void ValidateActionTime(
        DateTimeOffset value,
        DateTimeOffset createdAt,
        [CallerArgumentExpression(nameof(value))]
        string? parameterName = null)
    {
        if (value < createdAt)
            throw new ArgumentException(
                "Дата действия не может быть раньше даты создания.",
                parameterName);
    }
}

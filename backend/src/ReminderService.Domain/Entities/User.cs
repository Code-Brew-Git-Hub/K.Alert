using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Entities;

public class User
{
    public User(Guid id, string displayName, DateTimeOffset createdAt)
    {
        ValidateId(id);
        ValidateDisplayName(displayName);

        Id = id;
        DisplayName = displayName.Trim();
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public string DisplayName { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public void Rename(string displayName)
    {
        ValidateDisplayName(displayName);

        DisplayName = displayName.Trim();
    }

    private static void ValidateDisplayName(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            throw new DomainValidationException(
                DomainValidationError.InvalidDisplayName,
                "Имя пользователя не должно быть пустым.");

        var normalizedName = displayName.Trim();

        if (normalizedName.Length > 100)
            throw new DomainValidationException(
                DomainValidationError.InvalidDisplayName,
                "Имя пользователя не должно быть длиннее 100 символов.");

        if (normalizedName.Any(character =>
                char.IsControl(character) || character is '\u2028' or '\u2029'))
            throw new DomainValidationException(
                DomainValidationError.InvalidDisplayName,
                "Имя пользователя не должно содержать переносы строк или управляющие символы.");
    }

    private static void ValidateId(Guid id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор пользователя не должен быть пустым.",
                nameof(id));
    }
}

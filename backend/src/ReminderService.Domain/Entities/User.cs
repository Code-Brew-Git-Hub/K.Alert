using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Entities;

public class User
{
    public User(Guid id, string displayName, DateTimeOffset createdAt)
    {
        DomainValidator.ValidateId(id, "Идентификатор пользователя");
        var normalizedName = ValidateAndNormalizeDisplayName(displayName);

        Id = id;
        DisplayName = normalizedName;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public string DisplayName { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public void Rename(string displayName)
    {
        DisplayName = ValidateAndNormalizeDisplayName(displayName);
    }

    private static string ValidateAndNormalizeDisplayName(string displayName)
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

        return normalizedName;
    }
}

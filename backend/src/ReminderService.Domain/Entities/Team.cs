using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Entities;

public class Team
{
    public Team(Guid id, string name, DateTimeOffset createdAt)
    {
        DomainValidator.ValidateId(id, "Идентификатор команды");
        var normalizedName = ValidateAndNormalizeName(name);

        Id = id;
        Name = normalizedName;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public void Rename(string name)
    {
        Name = ValidateAndNormalizeName(name);
    }

    private static string ValidateAndNormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainValidationException(
                DomainValidationError.InvalidName,
                "Название команды не должно быть пустым.");

        var normalizedName = name.Trim();

        if (normalizedName.Length > 100)
            throw new DomainValidationException(
                DomainValidationError.InvalidName,
                "Название команды не должно быть длиннее 100 символов.");

        return normalizedName;
    }
}

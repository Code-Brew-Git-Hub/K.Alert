using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Entities;

public class DeliveryChannel
{
    private const int MaxCustomNameLength = 100;

    public DeliveryChannel(
        Guid id,
        Guid teamId,
        string name,
        ChannelType type,
        string settings,
        DateTimeOffset createdAt)
    {
        DomainValidator.ValidateId(id, "Идентификатор канала");
        DomainValidator.ValidateId(teamId, "Идентификатор команды");
        var normalizedName = ValidateAndNormalizeName(name);
        ValidateChannelType(type);
        TelegramDestination.Validate(settings, nameof(settings));

        Id = id;
        TeamId = teamId;
        Name = normalizedName;
        Type = type;
        Settings = settings;
        IsEnabled = true;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid TeamId { get; private set; }
    public string Name { get; private set; }
    public ChannelType Type { get; private set; }
    public string Settings { get; private set; }
    public bool IsEnabled { get; private set; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset? DeletedAt { get; private set; }

    public void Rename(string name)
    {
        ValidateNotDeleted();
        Name = ValidateAndNormalizeCustomName(name);
    }

    public void Enable()
    {
        ValidateNotDeleted();

        IsEnabled = true;
    }

    public void Disable()
    {
        ValidateNotDeleted();

        IsEnabled = false;
    }

    public void Delete(DateTimeOffset deletedAt)
    {
        ValidateDeletionTime(deletedAt);

        if (DeletedAt.HasValue)
            return;

        DeletedAt = deletedAt;
        IsEnabled = false;
    }

    private void ValidateNotDeleted()
    {
        if (DeletedAt.HasValue)
            throw new DomainRuleException(
                DomainError.DeliveryChannelDeleted,
                "Нельзя изменить удалённый канал.");
    }

    private static string ValidateAndNormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainValidationException(
                DomainValidationError.InvalidName,
                "Название канала не должно быть пустым.");

        return name.Trim();
    }

    private static void ValidateChannelType(ChannelType type)
    {
        if (!Enum.IsDefined(type))
            throw new ArgumentOutOfRangeException(
                nameof(type),
                type,
                "Указан неизвестный тип канала.");
    }

    private static string ValidateAndNormalizeCustomName(string name)
    {
        var normalizedName = ValidateAndNormalizeName(name);

        if (normalizedName.Length > MaxCustomNameLength)
            throw new DomainValidationException(
                DomainValidationError.InvalidName,
                $"Название канала не должно быть длиннее {MaxCustomNameLength} символов.");

        return normalizedName;
    }

    private void ValidateDeletionTime(DateTimeOffset deletedAt)
    {
        if (deletedAt < CreatedAt)
            throw new ArgumentException(
                "Дата удаления не может быть раньше даты создания.",
                nameof(deletedAt));
    }
}

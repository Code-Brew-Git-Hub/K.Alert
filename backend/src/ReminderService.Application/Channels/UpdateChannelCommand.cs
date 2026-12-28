using ReminderService.Application.Common;
using ReminderService.Application.Errors;

namespace ReminderService.Application.Channels;

public sealed record UpdateChannelCommand(
    Guid TeamId,
    Guid ChannelId,
    OptionalField<string> Name = default,
    OptionalField<bool?> IsEnabled = default)
{
    internal void Validate()
    {
        ChannelValidation.ValidateId(ChannelId);
        if (!Name.IsSpecified && !IsEnabled.IsSpecified)
            throw new ApplicationValidationException("name", "Передайте название или состояние канала.");
        if (Name.IsSpecified && (string.IsNullOrWhiteSpace(Name.Value) || Name.Value.Trim().Length > 100))
            throw new ApplicationValidationException("name", "Название должно содержать от 1 до 100 символов.");
        if (IsEnabled.IsSpecified && IsEnabled.Value is null)
            throw new ApplicationValidationException("isEnabled", "Состояние не может быть null.");
    }
}

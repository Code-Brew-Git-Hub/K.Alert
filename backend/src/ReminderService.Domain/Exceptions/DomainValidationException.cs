using ReminderService.Domain.Enums;

namespace ReminderService.Domain.Exceptions;

public sealed class DomainValidationException(DomainValidationError error, string message) : DomainException(message)
{
    public DomainValidationError Error { get; } = error;
}

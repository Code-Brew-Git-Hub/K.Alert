using ReminderService.Domain.Enums;

namespace ReminderService.Domain.Exceptions;

public sealed class DomainRuleException(DomainError error, string message) : DomainException(message)
{
    public DomainError Error { get; } = error;
}

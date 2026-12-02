using ReminderService.Domain.Enums;

namespace ReminderService.Domain.Exceptions;

public sealed class DomainException : InvalidOperationException
{
    public DomainException(DomainError error, string message)
        : base(message)
    {
        Error = error;
    }

    public DomainError Error { get; }
}

using ReminderService.Domain.Enums;

namespace ReminderService.Domain.Exceptions;

public sealed class DeliveryOperationException : InvalidOperationException
{
    public DeliveryOperationException(DeliveryError error, string message)
        : base(message)
    {
        Error = error;
    }

    public DeliveryError Error { get; }
}

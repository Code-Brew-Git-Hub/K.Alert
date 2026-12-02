namespace ReminderService.Domain.Enums;

public enum DomainError
{
    InvalidDeliveryState,
    DeliveryClaimMismatch,
    DeliveryClaimExpired,
    DeliveryResultConflict,
    DeliveryChannelDeleted
}

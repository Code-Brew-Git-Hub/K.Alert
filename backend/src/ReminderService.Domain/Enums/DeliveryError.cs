namespace ReminderService.Domain.Enums;

public enum DeliveryError
{
    InvalidState,
    ClaimMismatch,
    ClaimExpired,
    ResultConflict
}

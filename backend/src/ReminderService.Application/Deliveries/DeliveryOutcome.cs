namespace ReminderService.Application.Deliveries;

public enum DeliveryOutcome
{
    Sent,
    RetryableFailure,
    Blocked
}

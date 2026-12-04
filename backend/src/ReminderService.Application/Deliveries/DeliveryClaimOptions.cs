namespace ReminderService.Application.Deliveries;

public sealed class DeliveryClaimOptions
{
    public TimeSpan LeaseDuration { get; init; } = TimeSpan.FromMinutes(5);
}

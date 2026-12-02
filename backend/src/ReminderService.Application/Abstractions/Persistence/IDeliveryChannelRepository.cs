namespace ReminderService.Application.Abstractions.Persistence;

public interface IDeliveryChannelRepository
{
    // Учитываются только включённые каналы без DeletedAt.
    Task<bool> HasActiveAsync(Guid teamId, CancellationToken cancellationToken);
}

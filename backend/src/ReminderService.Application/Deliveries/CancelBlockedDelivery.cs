using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;

namespace ReminderService.Application.Deliveries;

public sealed class CancelBlockedDelivery(
    IDeliveryRepository deliveries,
    TeamAccessService teamAccess,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task<DeliveryDetails> ExecuteAsync(
        Guid teamId,
        Guid deliveryId,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (deliveryId == Guid.Empty)
            throw new ApplicationValidationException("deliveryId", "Укажите идентификатор доставки.");
        cancellationToken.ThrowIfCancellationRequested();

        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireMemberAsync(teamId, currentUserId, token);
            var entry = await deliveries.GetForTeamUpdateAsync(teamId, deliveryId, token)
                        ?? throw new ApplicationErrorException(ApplicationError.DeliveryNotFound,
                            "Доставка не найдена.");
            token.ThrowIfCancellationRequested();
            entry.Delivery.Cancel(timeProvider.GetUtcNow());
            return DeliveryDetails.From(entry.Delivery, entry.ChannelName);
        }, cancellationToken);
    }
}

using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;

namespace ReminderService.Application.Deliveries;

public sealed class ClaimDeliveries(
    IDeliveryRepository deliveries,
    ITransactionRunner transactions,
    TimeProvider timeProvider,
    DeliveryClaimOptions options)
{
    public Task<IReadOnlyList<ClaimedDelivery>> ExecuteAsync(
        int maxCount = 1,
        CancellationToken cancellationToken = default)
    {
        if (maxCount is < 1 or > 10)
            throw new ApplicationValidationException("maxCount", "Число заданий должно быть от 1 до 10.");

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.LeaseDuration, TimeSpan.Zero);
        cancellationToken.ThrowIfCancellationRequested();

        return transactions.RunAsync<IReadOnlyList<ClaimedDelivery>>(async token =>
        {
            token.ThrowIfCancellationRequested();
            var readyAt = timeProvider.GetUtcNow();
            var candidates = await deliveries.ListReadyForUpdateAsync(readyAt, maxCount, token);
            // Срок захвата отсчитывается после получения блокировок.
            var now = timeProvider.GetUtcNow();
            var leaseUntil = now.Add(options.LeaseDuration);
            var result = new List<ClaimedDelivery>(candidates.Count);
            foreach (var candidate in candidates)
            {
                token.ThrowIfCancellationRequested();
                var delivery = candidate.Delivery;
                var occurrence = candidate.Occurrence;
                var claimToken = Guid.NewGuid();
                delivery.Claim(claimToken, leaseUntil, now);
                result.Add(new ClaimedDelivery(
                    delivery.Id, delivery.OccurrenceId, occurrence.ScheduledAt,
                    delivery.ChannelTypeSnapshot, delivery.DestinationSnapshot,
                    occurrence.TitleSnapshot, occurrence.TextSnapshot,
                    delivery.AttemptCount, claimToken, leaseUntil));
            }

            return result;
        }, cancellationToken);
    }
}

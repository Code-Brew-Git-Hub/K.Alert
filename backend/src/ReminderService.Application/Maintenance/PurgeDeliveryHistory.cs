using ReminderService.Application.Abstractions.Persistence;

namespace ReminderService.Application.Maintenance;

public sealed class PurgeDeliveryHistory(
    IMaintenanceStore store,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(90);

    public Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(
            ct => store.DeleteOldDeliveryHistoryAsync(timeProvider.GetUtcNow() - Retention, ct), cancellationToken);
    }
}

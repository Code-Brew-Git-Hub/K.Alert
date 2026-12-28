using ReminderService.Application.Abstractions.Persistence;

namespace ReminderService.Application.Maintenance;

public sealed class PurgeSessions(
    IMaintenanceStore store,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(
            ct => store.DeleteInactiveSessionsAsync(timeProvider.GetUtcNow(), ct), cancellationToken);
    }
}

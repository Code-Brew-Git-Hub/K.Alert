using ReminderService.Application.Abstractions.Persistence;

namespace ReminderService.Application.Maintenance;

public sealed class PurgeChatConnections(
    IMaintenanceStore store,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    private static readonly TimeSpan Retention = TimeSpan.FromHours(24);

    public Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(
            ct => store.DeleteOldChatConnectionsAsync(timeProvider.GetUtcNow() - Retention, ct), cancellationToken);
    }
}

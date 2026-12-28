using ReminderService.Application.Abstractions.Persistence;

namespace ReminderService.Infrastructure.Persistence;

internal sealed class TransactionRunner(ReminderServiceDbContext dbContext) : ITransactionRunner
{
    public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        ValidateTransaction();

        dbContext.ChangeTracker.Clear();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await action(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (Exception exception) when (DatabaseExceptionMapper.Map(exception) is { } mapped)
        {
            throw mapped;
        }
        finally
        {
            // Disposing an uncommitted transaction rolls it back. Clear tracked state for the next operation.
            dbContext.ChangeTracker.Clear();
        }
    }

    private void ValidateTransaction()
    {
        if (dbContext.Database.CurrentTransaction is not null)
            throw new InvalidOperationException("A transaction is already active in this scope.");
    }
}

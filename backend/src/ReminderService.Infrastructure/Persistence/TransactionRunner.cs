using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Infrastructure.Persistence.Configurations;

namespace ReminderService.Infrastructure.Persistence;

internal sealed class TransactionRunner(ReminderServiceDbContext dbContext) : ITransactionRunner
{
    public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (dbContext.Database.CurrentTransaction is not null)
            throw new InvalidOperationException("A transaction is already active in this scope.");

        dbContext.ChangeTracker.Clear();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await action(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateException exception) when (IsDuplicateEmail(exception.InnerException))
        {
            throw new ApplicationErrorException(ApplicationError.EmailAlreadyExists, "Этот email уже зарегистрирован.");
        }
        catch (PostgresException exception) when (IsDuplicateEmail(exception))
        {
            throw new ApplicationErrorException(ApplicationError.EmailAlreadyExists, "Этот email уже зарегистрирован.");
        }
        finally
        {
            // Disposing an uncommitted transaction rolls it back. Clear tracked state for the next operation.
            dbContext.ChangeTracker.Clear();
        }
    }

    private static bool IsDuplicateEmail(Exception? exception)
    {
        return exception is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: UserAccountConfiguration.UniqueEmailIndex
        };
    }
}

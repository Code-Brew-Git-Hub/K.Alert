using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReminderService.Application.Errors;
using ReminderService.Domain.Entities;
using ReminderService.Infrastructure.Persistence.Configurations;

namespace ReminderService.Infrastructure.Persistence;

internal static class DatabaseExceptionMapper
{
    internal static ApplicationErrorException? Map(Exception exception)
    {
        if (exception is DbUpdateConcurrencyException concurrency)
        {
            if (concurrency.Entries.Any(entry => entry.Entity is Reminder))
                return new ApplicationErrorException(ApplicationError.VersionConflict,
                    "Версия напоминания изменилась.", exception);

            return null;
        }

        var cause = exception is DbUpdateException update ? update.InnerException : exception;
        if (cause is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: UserAccountConfiguration.UniqueEmailIndex
            })
            return new ApplicationErrorException(ApplicationError.EmailAlreadyExists,
                "Этот email уже зарегистрирован.", exception);

        return null;
    }
}

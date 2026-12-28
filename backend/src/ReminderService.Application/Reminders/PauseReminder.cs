using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;

namespace ReminderService.Application.Reminders;

public sealed class PauseReminder(
    IReminderRepository reminders,
    TeamAccessService teamAccess,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task<ReminderDetails> ExecuteAsync(
        ReminderStateCommand command,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        command.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireMemberAsync(command.TeamId, currentUserId, token);
            var reminder = await reminders.GetForTeamUpdateAsync(command.TeamId, command.ReminderId, token)
                           ?? throw new ApplicationErrorException(ApplicationError.ReminderNotFound,
                               "Напоминание не найдено.");
            // Версия проверяется до состояния, включая запросы без изменений.
            if (reminder.Version != command.Version)
                throw new ApplicationErrorException(ApplicationError.VersionConflict, "Версия напоминания изменилась.");

            token.ThrowIfCancellationRequested();
            reminder.Pause(timeProvider.GetUtcNow());
            return ReminderDetails.From(reminder);
        }, cancellationToken);
    }
}

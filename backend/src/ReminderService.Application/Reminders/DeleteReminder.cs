using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Reminders;

public sealed class DeleteReminder(
    IReminderRepository reminders,
    TeamAccessService teamAccess,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task ExecuteAsync(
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
            var reminder = await reminders.GetForTeamUpdateAsync(
                               command.TeamId, command.ReminderId, token, true)
                           ?? throw new ApplicationErrorException(ApplicationError.ReminderNotFound,
                               "Напоминание не найдено.");
            token.ThrowIfCancellationRequested();
            // Успешный повтор не зависит от версии и не меняет время удаления.
            if (reminder.Status == ReminderStatus.Deleted)
                return true;
            if (reminder.Version != command.Version)
                throw new ApplicationErrorException(ApplicationError.VersionConflict, "Версия напоминания изменилась.");

            reminder.Delete(timeProvider.GetUtcNow());
            return true;
        }, cancellationToken);
    }
}

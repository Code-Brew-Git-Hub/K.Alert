using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;

namespace ReminderService.Application.Reminders;

public sealed class UpdateReminderContent(
    IReminderRepository reminders,
    TeamAccessService teamAccess,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task<ReminderDetails> ExecuteAsync(
        UpdateReminderContentCommand command,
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
            if (reminder.Version != command.Version)
                throw new ApplicationErrorException(ApplicationError.VersionConflict, "Версия напоминания изменилась.");

            token.ThrowIfCancellationRequested();
            try
            {
                reminder.UpdateContent(
                    command.Title.IsSpecified ? command.Title.Value! : reminder.Title,
                    command.Text.IsSpecified ? command.Text.Value! : reminder.Text,
                    timeProvider.GetUtcNow());
            }
            catch (ArgumentException exception) when (exception.ParamName is "title" or "text")
            {
                throw new ApplicationValidationException(exception.ParamName, exception.Message);
            }

            return ReminderDetails.From(reminder);
        }, cancellationToken);
    }
}

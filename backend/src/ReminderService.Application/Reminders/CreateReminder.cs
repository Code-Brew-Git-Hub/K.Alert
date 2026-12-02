using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Domain.Entities;

namespace ReminderService.Application.Reminders;

public sealed class CreateReminder(
    ITeamRepository teams,
    ITeamMemberRepository members,
    IDeliveryChannelRepository channels,
    IReminderRepository reminders,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task<ReminderDetails> ExecuteAsync(
        CreateReminderCommand command,
        Guid currentUserId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (currentUserId == Guid.Empty)
            throw new ArgumentException("Требуется идентификатор текущего пользователя.", nameof(currentUserId));

        if (command.TeamId == Guid.Empty)
            throw new ApplicationValidationException("teamId", "Идентификатор команды не должен быть пустым.");

        return transactions.RunAsync(async token =>
        {
            token.ThrowIfCancellationRequested();
            if (!await teams.LockAsync(command.TeamId, token)
                || !await members.IsMemberAsync(command.TeamId, currentUserId, token))
                throw new ApplicationErrorException(
                    ApplicationError.TeamNotFound, "Команда не найдена.");

            if (!await channels.HasActiveAsync(command.TeamId, token))
                throw new ApplicationErrorException(
                    ApplicationError.NoActiveChannels,
                    "Для создания напоминания нужен активный канал доставки.");

            var now = timeProvider.GetUtcNow();
            Reminder reminder;
            try
            {
                reminder = new Reminder(
                    Guid.NewGuid(), command.TeamId, command.Title, command.Text,
                    command.StartLocalDate, command.LocalTime, command.TimeZoneId,
                    command.RepeatUnit, command.RepeatInterval, command.EndLocalDate,
                    currentUserId, now);
            }
            catch (ArgumentException exception) when (exception.ParamName is
                       "title" or "text" or "startLocalDate" or "timeZoneId"
                       or "repeatUnit" or "repeatInterval" or "endLocalDate")
            {
                // Переводим только отказы конструктора по пользовательским полям.
                throw new ApplicationValidationException(exception.ParamName, exception.Message);
            }

            await reminders.AddAsync(reminder, token);
            return new ReminderDetails(
                reminder.Id, reminder.TeamId, reminder.Title, reminder.Text,
                reminder.StartLocalDate, reminder.LocalTime, reminder.TimeZoneId,
                reminder.RepeatUnit, reminder.RepeatInterval, reminder.EndLocalDate,
                reminder.NextOccurrenceAt, reminder.Status, reminder.CreatedByUserId,
                reminder.CreatedAt, reminder.UpdatedAt, reminder.Version);
        }, cancellationToken);
    }
}

using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Application.Errors;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Exceptions;
using ReminderService.Domain.Scheduling;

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
                var schedule = new ReminderSchedule(command.StartLocalDate, command.LocalTime, command.TimeZoneId,
                    command.RepeatUnit, command.RepeatInterval, command.EndLocalDate);
                reminder = new Reminder(Guid.NewGuid(), command.TeamId, command.Title, command.Text, schedule,
                    currentUserId, now);
            }
            catch (DomainValidationException exception)
            {
                throw ApplicationValidationException.FromDomain(exception);
            }

            await reminders.AddAsync(reminder, token);
            return ReminderDetails.From(reminder);
        }, cancellationToken);
    }
}

using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Reminders;

public sealed class ChangeReminderSchedule(
    IReminderRepository reminders,
    IDeliveryChannelRepository channels,
    TeamAccessService teamAccess,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task<ReminderDetails> ExecuteAsync(
        ChangeReminderScheduleCommand command,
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
                reminder.ChangeSchedule(command.StartLocalDate, command.LocalTime, command.TimeZoneId,
                    command.RepeatUnit, command.RepeatInterval, command.EndLocalDate, timeProvider.GetUtcNow());
            }
            catch (ArgumentException exception) when (exception.ParamName is
                                                          "startLocalDate" or "timeZoneId" or "repeatUnit"
                                                          or "repeatInterval" or "endLocalDate")
            {
                throw new ApplicationValidationException(exception.ParamName, exception.Message);
            }

            // При отказе вся транзакция откатывается, включая изменение сущности.
            if (reminder.Version != command.Version && reminder.Status == ReminderStatus.Active
                                                    && !await channels.HasActiveAsync(command.TeamId, token))
                throw new ApplicationErrorException(ApplicationError.NoActiveChannels,
                    "Для активного расписания нужен активный канал доставки.");

            return ReminderDetails.From(reminder);
        }, cancellationToken);
    }
}

using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;

namespace ReminderService.Application.Reminders;

public sealed class GetReminder(
    IReminderReader reminders,
    TeamAccessService teamAccess,
    ITransactionRunner transactions)
{
    public Task<ReminderDetails> ExecuteAsync(
        Guid teamId,
        Guid reminderId,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (reminderId == Guid.Empty)
            throw new ApplicationValidationException("reminderId", "Укажите идентификатор напоминания.");
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireMemberAsync(teamId, currentUserId, token);
            return await reminders.GetForTeamAsync(teamId, reminderId, token)
                   ?? throw new ApplicationErrorException(ApplicationError.ReminderNotFound, "Напоминание не найдено.");
        }, cancellationToken);
    }
}

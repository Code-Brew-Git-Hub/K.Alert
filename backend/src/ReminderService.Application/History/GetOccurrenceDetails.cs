using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Deliveries;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;

namespace ReminderService.Application.History;

public sealed class GetOccurrenceDetails(
    IOccurrenceHistoryReader history,
    TeamAccessService teamAccess,
    ITransactionRunner transactions)
{
    public Task<OccurrenceDetails> ExecuteAsync(
        Guid teamId,
        Guid occurrenceId,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (occurrenceId == Guid.Empty)
            throw new ApplicationValidationException("occurrenceId", "Укажите идентификатор срабатывания.");
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireMemberAsync(teamId, currentUserId, token);
            var entry = await history.GetForTeamAsync(teamId, occurrenceId, token)
                        ?? throw new ApplicationErrorException(ApplicationError.OccurrenceNotFound,
                            "Срабатывание не найдено.");
            token.ThrowIfCancellationRequested();
            var deliveries = entry.Deliveries.OrderBy(x => x.Delivery.CreatedAt).ThenBy(x => x.Delivery.Id)
                .Select(x => DeliveryDetails.From(x.Delivery, x.ChannelName)).ToArray();
            return new OccurrenceDetails(entry.Occurrence, deliveries);
        }, cancellationToken);
    }
}

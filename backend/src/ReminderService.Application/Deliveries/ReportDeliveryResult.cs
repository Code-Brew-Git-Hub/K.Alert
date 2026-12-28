using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Deliveries;

public sealed class ReportDeliveryResult(
    IDeliveryRepository deliveries,
    ITransactionRunner transactions,
    RetryPolicy retryPolicy,
    TimeProvider timeProvider)
{
    public Task ExecuteAsync(
        ReportDeliveryResultCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        command.Validate();
        cancellationToken.ThrowIfCancellationRequested();

        return transactions.RunAsync(async token =>
        {
            token.ThrowIfCancellationRequested();
            var delivery = await deliveries.GetForUpdateAsync(command.DeliveryId, token)
                           ?? throw new ApplicationErrorException(ApplicationError.DeliveryNotFound,
                               "Доставка не найдена.");
            token.ThrowIfCancellationRequested();
            var now = timeProvider.GetUtcNow();
            switch (command.Outcome)
            {
                case DeliveryOutcome.Sent:
                    delivery.MarkSent(command.ClaimToken, command.SentAt!.Value, now, command.ExternalMessageId);
                    break;
                case DeliveryOutcome.RetryableFailure:
                    // Для повторов доменная модель сопоставляет уже принятый результат.
                    // Сохранённое время следующей попытки не пересчитывается.
                    var nextAttemptAt = delivery.Status == DeliveryStatus.Processing
                        ? retryPolicy.GetNextAttemptAt(delivery.AttemptCount, now, command.RetryAfterSeconds)
                        : delivery.NextAttemptAt ?? now;
                    delivery.ScheduleRetry(command.ClaimToken, command.Error!.Message, nextAttemptAt, now);
                    break;
                case DeliveryOutcome.Blocked:
                    delivery.Block(command.ClaimToken, command.Error!.Message, now);
                    break;
            }

            return true;
        }, cancellationToken);
    }
}

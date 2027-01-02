using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Domain.Entities;

namespace ReminderService.Application.Scheduling;

public sealed class ProcessDueReminders(
    IReminderRepository reminders,
    IDeliveryChannelRepository channels,
    IOccurrenceRepository occurrences,
    IDeliveryRepository deliveries,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public async Task<int> ExecuteAsync(
        int maxCount = 100,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxCount, 100);
        cancellationToken.ThrowIfCancellationRequested();

        // Фиксируем границу порции, чтобы новые наступившие сроки дождались следующего прохода.
        var dueAt = timeProvider.GetUtcNow();
        var processedCount = 0;
        while (processedCount < maxCount)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var processed = await transactions.RunAsync(async token =>
            {
                token.ThrowIfCancellationRequested();
                var reminder = await reminders.GetNextDueForUpdateAsync(dueAt, token);
                if (reminder is null)
                    return false;

                var now = timeProvider.GetUtcNow();
                var occurrence = new ReminderOccurrence(
                    Guid.NewGuid(), reminder.Id, reminder.NextOccurrenceAt!.Value,
                    reminder.Title, reminder.Text, now);
                var activeChannels = await channels.ListActiveAsync(reminder.TeamId, token);

                await occurrences.AddAsync(occurrence, token);
                foreach (var channel in activeChannels)
                {
                    token.ThrowIfCancellationRequested();
                    var delivery = new Delivery(
                        Guid.NewGuid(), occurrence.Id, channel.Id,
                        channel.Type, channel.Settings, now);
                    await deliveries.AddAsync(delivery, token);
                }

                // Срабатывание без каналов также сохраняется в истории и продвигает расписание.
                reminder.AdvanceSchedule(now);
                return true;
            }, cancellationToken);

            if (!processed)
                break;

            processedCount++;
        }

        return processedCount;
    }
}

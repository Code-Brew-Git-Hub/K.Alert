using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Reminders;

internal sealed class OccurrenceRepository(ReminderServiceDbContext dbContext) : IOccurrenceRepository
{
    public async Task AddAsync(ReminderOccurrence occurrence, CancellationToken cancellationToken)
    {
        await dbContext.ReminderOccurrences.AddAsync(occurrence, cancellationToken);
    }
}

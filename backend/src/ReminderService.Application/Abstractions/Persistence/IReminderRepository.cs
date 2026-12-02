using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IReminderRepository
{
    // Добавляет сущность в общую транзакцию. Фиксацией управляет ITransactionRunner.
    Task AddAsync(Reminder reminder, CancellationToken cancellationToken);
}

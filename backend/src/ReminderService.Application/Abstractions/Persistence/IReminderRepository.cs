using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IReminderRepository
{
    // Возвращает отслеживаемую сущность в текущей транзакции.
    // Выборка Active с NextOccurrenceAt <= dueAt, сортировка NextOccurrenceAt, Id.
    // Блокирует строку до завершения транзакции, пропускает занятые строки
    // (FOR UPDATE SKIP LOCKED), повторно проверяет условие после получения блокировки.
    // Пользовательские изменения используют совместимую блокировку/проверку Version.
    Task<Reminder?> GetNextDueForUpdateAsync(DateTimeOffset dueAt, CancellationToken cancellationToken);

    // Добавляет сущность в общую транзакцию. Фиксацией управляет ITransactionRunner.
    Task AddAsync(Reminder reminder, CancellationToken cancellationToken);
}

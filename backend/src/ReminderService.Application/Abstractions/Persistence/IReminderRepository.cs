using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IReminderRepository
{
    // Возвращает отслеживаемое неудалённое напоминание указанной команды
    // с блокировкой строки до конца транзакции. После получения блокировки
    // состояние перечитывается. Блокировка согласована с планировщиком.
    Task<Reminder?> GetForTeamUpdateAsync(Guid teamId, Guid reminderId, CancellationToken cancellationToken);

    // Возвращает отслеживаемую сущность в текущей транзакции.
    // Выборка Active с NextOccurrenceAt <= dueAt, сортировка NextOccurrenceAt, Id.
    // Блокирует строку до завершения транзакции, пропускает занятые строки
    // (FOR UPDATE SKIP LOCKED), повторно проверяет условие после получения блокировки.
    // Пользовательские изменения используют совместимую блокировку/проверку Version.
    Task<Reminder?> GetNextDueForUpdateAsync(DateTimeOffset dueAt, CancellationToken cancellationToken);

    // Добавляет сущность в общую транзакцию. Фиксацией управляет ITransactionRunner.
    Task AddAsync(Reminder reminder, CancellationToken cancellationToken);
}

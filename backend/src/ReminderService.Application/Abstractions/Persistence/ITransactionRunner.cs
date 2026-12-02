namespace ReminderService.Application.Abstractions.Persistence;

public interface ITransactionRunner
{
    // Все репозитории используют одну транзакцию и контекст хранения.
    // После action сохраняет изменения и фиксирует транзакцию до возврата результата.
    // Исключение или отмена приводят к откату и пробрасываются вызывающему коду.
    Task<T> RunAsync<T>(
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken);
}

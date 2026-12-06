namespace ReminderService.Application.Abstractions.Persistence;

public interface ITransactionRunner
{
    // Все репозитории используют одну транзакцию и контекст хранения.
    // Каждый запуск использует свежий контекст отслеживания. Отслеживаемые изменения
    // не переносятся между транзакциями, в том числе после отката.
    // После action сохраняет изменения и фиксирует транзакцию до возврата результата.
    // Исключение или отмена приводят к откату и пробрасываются вызывающему коду.
    Task<T> RunAsync<T>(
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken);
}

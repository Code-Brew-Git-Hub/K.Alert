namespace ReminderService.Application.Abstractions.Persistence.Channels.Telegram;

public interface ITelegramConfirmationLock
{
    // Блокировка запроса общая для всех экземпляров API. Действует на протяжении callback,
    // включая отправку и обе транзакции, и освобождается при любом исходе.
    // Очистка пропускает запросы с удерживаемой блокировкой. Захват выполняется до блокировки Team.
    Task<T> RunAsync<T>(Guid requestId, Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken);
}

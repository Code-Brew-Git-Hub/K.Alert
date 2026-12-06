using ReminderService.Application.Common;
using ReminderService.Application.History;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IOccurrenceHistoryReader
{
    // Ограничивает выборку командой через Occurrence -> Reminder, включая удалённые записи.
    // Все фильтры применяются совместно. Границы ScheduledAt включительны.
    // Сортировка ScheduledAt DESC, Id ASC; Offset считается в long.
    // TotalCount учитывает фильтры до пагинации, даже для страницы за пределами списка.
    // Счётчики рассчитываются по всем доставкам срабатывания без загрузки заданий в Application.
    // Items, счётчики и TotalCount читаются из одного согласованного снимка БД.
    Task<PagedResult<OccurrenceListItem>> ListAsync(
        Guid teamId, ListOccurrencesQuery query, CancellationToken cancellationToken);

    // Читает срабатывание указанной команды, все его доставки и текущие имена каналов
    // из одного согласованного снимка БД. Удалённые напоминания/каналы включаются.
    // Записи возвращаются как снимки для чтения, последующие обновления их не меняют.
    Task<OccurrenceWithDeliveries?> GetForTeamAsync(
        Guid teamId, Guid occurrenceId, CancellationToken cancellationToken);
}

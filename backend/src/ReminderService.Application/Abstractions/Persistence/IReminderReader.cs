using ReminderService.Application.Common;
using ReminderService.Application.Reminders;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IReminderReader
{
    // Возвращает неудалённые напоминания только указанной команды.
    // Фильтры Status и Search применяются совместно. Search уже нормализован,
    // ищет буквальную подстроку названия без учёта регистра (включая %, _ и обратную косую черту).
    // Сортировка CreatedAt DESC, Id ASC. Offset рассчитывается в long.
    // TotalCount учитывает фильтры до пагинации и сохраняется для пустой страницы.
    // Items и TotalCount читаются из согласованного снимка БД.
    // Наличие активных каналов не проверяется.
    Task<PagedResult<ReminderDetails>> ListAsync(
        Guid teamId, ListRemindersQuery query, CancellationToken cancellationToken);

    // Возвращает снимок неудалённого напоминания указанной команды.
    // Для удалённой, отсутствующей записи и записи другой команды возвращает null.
    Task<ReminderDetails?> GetForTeamAsync(
        Guid teamId, Guid reminderId, CancellationToken cancellationToken);
}

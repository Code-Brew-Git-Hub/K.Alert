using ReminderService.Application.Teams;

namespace ReminderService.Application.Abstractions.Persistence;

public interface ITeamReader
{
    // Только команды с текущим участием пользователя, без пагинации.
    // Сортировка CreatedAt DESC, Id ASC. Роль берётся из TeamMember.
    // Возвращает снимки для чтения, последующие изменения их не меняют.
    Task<IReadOnlyList<TeamDetails>> ListForUserAsync(Guid userId, CancellationToken cancellationToken);

    // Читает команду вместе с текущей ролью пользователя одной согласованной выборкой.
    // Для отсутствующей команды или отсутствия участия возвращает null.
    Task<TeamDetails?> GetForUserAsync(Guid teamId, Guid userId, CancellationToken cancellationToken);
}

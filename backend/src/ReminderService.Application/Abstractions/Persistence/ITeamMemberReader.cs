using ReminderService.Application.Teams.Members;

namespace ReminderService.Application.Abstractions.Persistence;

public interface ITeamMemberReader
{
    // Текущие участники указанной команды с именами из User, без email.
    // Без пагинации, сортировка JoinedAt ASC, UserId ASC. Возвращает снимки для чтения.
    Task<IReadOnlyList<TeamMemberDetails>> ListAsync(Guid teamId, CancellationToken cancellationToken);

    Task<TeamMemberDetails?> GetAsync(Guid teamId, Guid userId, CancellationToken cancellationToken);
}

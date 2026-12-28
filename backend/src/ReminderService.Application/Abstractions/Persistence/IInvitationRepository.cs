using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IInvitationRepository
{
    // Все изменения используют общую транзакцию и блокировку Team.
    // TokenHash уникален. Исходный секрет в хранилище не передаётся.
    Task AddAsync(TeamInvitation invitation, CancellationToken cancellationToken);

    Task<IReadOnlyList<TeamInvitation>> ListForTeamAsync(Guid teamId, CancellationToken cancellationToken);

    // Возвращает согласованный снимок приглашения и команды для публичного просмотра
    // и определения команды перед блокировкой. Не изменяет состояние и не захватывает строки.
    Task<InvitationWithTeam?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    // После блокировки Team перечитывает приглашение указанной команды с блокировкой
    // строки приглашения до конца транзакции. Возвращает актуальную отслеживаемую сущность.
    // Не переиспользует снимок, прочитанный до блокировки. Порядок блокировок: Team -> Invitation.
    Task<InvitationWithTeam?>
        GetForTeamUpdateAsync(Guid teamId, Guid invitationId, CancellationToken cancellationToken);
}

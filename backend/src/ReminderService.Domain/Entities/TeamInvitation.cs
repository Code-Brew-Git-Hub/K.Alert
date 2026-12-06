using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Entities;

public class TeamInvitation
{
    public TeamInvitation(
        Guid id,
        Guid teamId,
        string tokenHash,
        Guid createdByUserId,
        DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор приглашения не должен быть пустым.",
                nameof(id));

        if (teamId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор команды не должен быть пустым.",
                nameof(teamId));

        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new ArgumentException(
                "Хеш токена не должен быть пустым.",
                nameof(tokenHash));

        if (createdByUserId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор автора не должен быть пустым.",
                nameof(createdByUserId));

        var expiresAt = createdAt.AddDays(7);

        Id = id;
        TeamId = teamId;
        TokenHash = tokenHash;
        CreatedByUserId = createdByUserId;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public Guid Id { get; private set; }
    public Guid TeamId { get; private set; }
    public string TokenHash { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public Guid? AcceptedByUserId { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public void Accept(Guid userId, DateTimeOffset acceptedAt)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор пользователя не должен быть пустым.",
                nameof(userId));

        ValidateActionTime(acceptedAt, nameof(acceptedAt));

        if (AcceptedAt.HasValue)
            throw new DomainException(
                DomainError.InvitationAlreadyAccepted,
                "Приглашение уже использовано.");

        if (RevokedAt.HasValue)
            throw new DomainException(
                DomainError.InvitationRevoked,
                "Приглашение отозвано.");

        if (acceptedAt >= ExpiresAt)
            throw new DomainException(
                DomainError.InvitationExpired,
                "Срок действия приглашения истёк.");

        AcceptedByUserId = userId;
        AcceptedAt = acceptedAt;
    }

    public void Revoke(DateTimeOffset revokedAt)
    {
        ValidateActionTime(revokedAt, nameof(revokedAt));

        if (AcceptedAt.HasValue)
            throw new DomainException(
                DomainError.InvitationAlreadyAccepted,
                "Нельзя отозвать использованное приглашение.");

        if (RevokedAt.HasValue || revokedAt >= ExpiresAt)
            return;

        RevokedAt = revokedAt;
    }

    private void ValidateActionTime(DateTimeOffset value, string parameterName)
    {
        if (value < CreatedAt)
            throw new ArgumentException(
                "Дата действия не может быть раньше даты создания.",
                parameterName);
    }
}

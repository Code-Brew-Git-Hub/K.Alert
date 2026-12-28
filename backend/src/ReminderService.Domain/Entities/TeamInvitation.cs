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
        ValidateId(id);
        ValidateTeamId(teamId);
        ValidateTokenHash(tokenHash);
        ValidateCreatedByUserId(createdByUserId);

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
    public DateTimeOffset ExpiresAt { get; }
    public Guid? AcceptedByUserId { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public void Accept(Guid userId, DateTimeOffset acceptedAt)
    {
        ValidateUserId(userId);
        ValidateActionTime(acceptedAt, nameof(acceptedAt));
        ValidateAcceptance(acceptedAt);

        AcceptedByUserId = userId;
        AcceptedAt = acceptedAt;
    }

    public void Revoke(DateTimeOffset revokedAt)
    {
        ValidateActionTime(revokedAt, nameof(revokedAt));
        ValidateRevocation();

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

    private static void ValidateId(Guid id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор приглашения не должен быть пустым.",
                nameof(id));
    }

    private static void ValidateTeamId(Guid teamId)
    {
        if (teamId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор команды не должен быть пустым.",
                nameof(teamId));
    }

    private static void ValidateCreatedByUserId(Guid createdByUserId)
    {
        if (createdByUserId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор автора не должен быть пустым.",
                nameof(createdByUserId));
    }

    private static void ValidateUserId(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор пользователя не должен быть пустым.",
                nameof(userId));
    }

    private static void ValidateTokenHash(string tokenHash)
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new ArgumentException(
                "Хеш токена не должен быть пустым.",
                nameof(tokenHash));
    }

    private void ValidateAcceptance(DateTimeOffset acceptedAt)
    {
        if (AcceptedAt.HasValue)
            throw new DomainRuleException(
                DomainError.InvitationAlreadyAccepted,
                "Приглашение уже использовано.");

        if (RevokedAt.HasValue)
            throw new DomainRuleException(
                DomainError.InvitationRevoked,
                "Приглашение отозвано.");

        if (acceptedAt >= ExpiresAt)
            throw new DomainRuleException(
                DomainError.InvitationExpired,
                "Срок действия приглашения истёк.");
    }

    private void ValidateRevocation()
    {
        if (AcceptedAt.HasValue)
            throw new DomainRuleException(
                DomainError.InvitationAlreadyAccepted,
                "Нельзя отозвать использованное приглашение.");
    }
}

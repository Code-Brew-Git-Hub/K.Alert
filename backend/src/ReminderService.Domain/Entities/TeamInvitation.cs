using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Entities;

public class TeamInvitation
{
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

    public TeamInvitation(
        Guid id,
        Guid teamId,
        string tokenHash,
        Guid createdByUserId,
        DateTimeOffset createdAt)
    {
        DomainValidator.ValidateId(id, "Идентификатор приглашения");
        DomainValidator.ValidateId(teamId, "Идентификатор команды");
        DomainValidator.ValidateTokenHash(tokenHash);
        DomainValidator.ValidateId(createdByUserId, "Идентификатор автора");

        var expiresAt = createdAt.Add(InvitationLifetime);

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
        DomainValidator.ValidateId(userId, "Идентификатор пользователя");
        DomainValidator.ValidateActionTime(acceptedAt, CreatedAt);
        ValidateAcceptance(acceptedAt);

        AcceptedByUserId = userId;
        AcceptedAt = acceptedAt;
    }

    public void Revoke(DateTimeOffset revokedAt)
    {
        DomainValidator.ValidateActionTime(revokedAt, CreatedAt);
        ValidateRevocation();

        if (RevokedAt.HasValue || revokedAt >= ExpiresAt)
            return;

        RevokedAt = revokedAt;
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

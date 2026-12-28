namespace ReminderService.Domain.Entities;

public class UserSession
{
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(7);

    public UserSession(
        Guid id,
        Guid userId,
        string tokenHash,
        DateTimeOffset createdAt)
    {
        DomainValidator.ValidateId(id, "Идентификатор сеанса");
        DomainValidator.ValidateId(userId, "Идентификатор пользователя");
        DomainValidator.ValidateTokenHash(tokenHash);

        // Рассчитываем до присваивания свойств:
        // дата должна допускать полный срок действия сеанса.
        var expiresAt = createdAt.Add(SessionLifetime);

        Id = id;
        UserId = userId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset ExpiresAt { get; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsActive(DateTimeOffset now)
    {
        return !RevokedAt.HasValue
               && now >= CreatedAt
               && now < ExpiresAt;
    }

    public void Revoke(DateTimeOffset revokedAt)
    {
        ValidateRevocationTime(revokedAt);

        if (RevokedAt.HasValue)
            return;

        RevokedAt = revokedAt;
    }

    private void ValidateRevocationTime(DateTimeOffset revokedAt)
    {
        if (revokedAt < CreatedAt)
            throw new ArgumentException(
                "Дата отзыва не может быть раньше даты создания.",
                nameof(revokedAt));
    }
}

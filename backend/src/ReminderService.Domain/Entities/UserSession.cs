namespace ReminderService.Domain.Entities;

public class UserSession
{
    public UserSession(
        Guid id,
        Guid userId,
        string tokenHash,
        DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор сеанса не должен быть пустым.",
                nameof(id));

        if (userId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор пользователя не должен быть пустым.",
                nameof(userId));

        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new ArgumentException(
                "Хеш токена не должен быть пустым.",
                nameof(tokenHash));

        // Рассчитываем до присваивания свойств:
        // дата должна допускать полный срок действия сеанса.
        var expiresAt = createdAt.AddDays(7);

        Id = id;
        UserId = userId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsActive(DateTimeOffset now)
    {
        return !RevokedAt.HasValue
               && now >= CreatedAt
               && now < ExpiresAt;
    }

    public void Revoke(DateTimeOffset revokedAt)
    {
        if (revokedAt < CreatedAt)
            throw new ArgumentException(
                "Дата отзыва не может быть раньше даты создания.",
                nameof(revokedAt));

        if (RevokedAt.HasValue)
            return;

        RevokedAt = revokedAt;
    }
}

using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Entities;

public class TelegramChatConnectionRequest
{
    public TelegramChatConnectionRequest(
        Guid id,
        Guid teamId,
        Guid createdByUserId,
        string tokenHash,
        DateTimeOffset createdAt)
    {
        ValidateId(id, nameof(id));
        ValidateId(teamId, nameof(teamId));
        ValidateId(createdByUserId, nameof(createdByUserId));

        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new ArgumentException(
                "Хеш токена не должен быть пустым.",
                nameof(tokenHash));

        var expiresAt = createdAt.AddMinutes(15);

        Id = id;
        TeamId = teamId;
        CreatedByUserId = createdByUserId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public Guid Id { get; private set; }
    public Guid TeamId { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public string TokenHash { get; private set; }

    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset ExpiresAt { get; }

    public long? ChatId { get; private set; }
    public string? ChatTitle { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }
    public Guid? ChannelId { get; private set; }

    public void SelectChat(
        long chatId,
        string chatTitle,
        DateTimeOffset now)
    {
        if (chatId >= 0)
            throw new ArgumentOutOfRangeException(
                nameof(chatId),
                chatId,
                "Идентификатор Telegram-группы должен быть отрицательным.");

        if (string.IsNullOrWhiteSpace(chatTitle))
            throw new ArgumentException(
                "Название Telegram-группы не должно быть пустым.",
                nameof(chatTitle));

        ValidateActionTime(now, nameof(now));

        // Вебхук может доставляться повторно.
        // Первый выбор сохраняется и больше не заменяется.
        if (CompletedAt.HasValue
            || ChatId.HasValue
            || now >= ExpiresAt)
            return;

        ChatId = chatId;
        ChatTitle = chatTitle;
    }

    public void Complete(Guid channelId, DateTimeOffset completedAt) =>
        Complete(channelId, completedAt, completedAt);

    public void Complete(Guid channelId, DateTimeOffset probeStartedAt, DateTimeOffset completedAt)
    {
        ValidateId(channelId, nameof(channelId));
        ValidateActionTime(completedAt, nameof(completedAt));

        // Успешный результат сохраняется и после истечения ссылки.
        if (CompletedAt.HasValue)
        {
            if (ChannelId != channelId)
                throw new DomainException(
                    DomainError.ConnectionRequestAlreadyCompleted,
                    "Запрос уже завершён с другим каналом.");

            return;
        }

        ValidateActionTime(probeStartedAt, nameof(probeStartedAt));
        if (completedAt < probeStartedAt)
            throw new ArgumentException(
                "Дата завершения не может быть раньше начала тестовой отправки.",
                nameof(completedAt));

        if (probeStartedAt >= ExpiresAt)
            throw new DomainException(
                DomainError.ConnectionRequestExpired,
                "Срок действия запроса подключения истёк.");

        if (!ChatId.HasValue)
            throw new DomainException(
                DomainError.ChatNotSelected,
                "Перед завершением подключения необходимо выбрать группу.");

        CompletedAt = completedAt;
        ChannelId = channelId;
    }

    private void ValidateActionTime(
        DateTimeOffset value,
        string parameterName)
    {
        if (value < CreatedAt)
            throw new ArgumentException(
                "Дата действия не может быть раньше даты создания.",
                parameterName);
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор не должен быть пустым.",
                parameterName);
    }
}

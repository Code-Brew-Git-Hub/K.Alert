using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Entities;

public class TelegramChatConnectionRequest
{
    private static readonly TimeSpan RequestLifetime = TimeSpan.FromMinutes(15);

    public TelegramChatConnectionRequest(
        Guid id,
        Guid teamId,
        Guid createdByUserId,
        string tokenHash,
        DateTimeOffset createdAt)
    {
        DomainValidator.ValidateId(id);
        DomainValidator.ValidateId(teamId);
        DomainValidator.ValidateId(createdByUserId);
        DomainValidator.ValidateTokenHash(tokenHash);

        var expiresAt = createdAt.Add(RequestLifetime);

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
        ValidateChatDetails(chatId, chatTitle);
        DomainValidator.ValidateActionTime(now, CreatedAt);

        // Вебхук может доставляться повторно.
        // Первый выбор сохраняется и больше не заменяется.
        if (CompletedAt.HasValue
            || ChatId.HasValue
            || now >= ExpiresAt)
            return;

        ChatId = chatId;
        ChatTitle = chatTitle;
    }

    // Сохраняет подтверждённый результат тестовой отправки. Срок ссылки проверяется до её начала.
    public void Complete(Guid channelId, DateTimeOffset completedAt)
    {
        DomainValidator.ValidateId(channelId);
        DomainValidator.ValidateActionTime(completedAt, CreatedAt);

        if (CompletedAt.HasValue)
        {
            ValidateRepeatedCompletion(channelId);

            return;
        }

        ValidateChatSelected();

        CompletedAt = completedAt;
        ChannelId = channelId;
    }

    private static void ValidateChatDetails(long chatId, string chatTitle)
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
    }

    private void ValidateRepeatedCompletion(Guid channelId)
    {
        if (ChannelId != channelId)
            throw new DomainRuleException(
                DomainError.ConnectionRequestAlreadyCompleted,
                "Запрос уже завершён с другим каналом.");
    }

    private void ValidateChatSelected()
    {
        if (!ChatId.HasValue)
            throw new DomainRuleException(
                DomainError.ChatNotSelected,
                "Перед завершением подключения необходимо выбрать группу.");
    }
}

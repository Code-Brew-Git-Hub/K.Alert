using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Entities;

public class Delivery
{
    public Delivery(
        Guid id,
        Guid occurrenceId,
        Guid channelId,
        ChannelType channelTypeSnapshot,
        string destinationSnapshot,
        DateTimeOffset createdAt)
    {
        ValidateId(id, nameof(id));
        ValidateId(occurrenceId, nameof(occurrenceId));
        ValidateId(channelId, nameof(channelId));
        ValidateChannelTypeSnapshot(channelTypeSnapshot);
        TelegramDestination.Validate(destinationSnapshot, nameof(destinationSnapshot));

        Id = id;
        OccurrenceId = occurrenceId;
        ChannelId = channelId;
        ChannelTypeSnapshot = channelTypeSnapshot;
        DestinationSnapshot = destinationSnapshot;

        Status = DeliveryStatus.Pending;
        AttemptCount = 0;
        NextAttemptAt = createdAt;

        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid OccurrenceId { get; private set; }
    public Guid ChannelId { get; private set; }

    public ChannelType ChannelTypeSnapshot { get; private set; }
    public string DestinationSnapshot { get; private set; }

    public DeliveryStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTimeOffset? NextAttemptAt { get; private set; }
    public DateTimeOffset? LeaseUntil { get; private set; }
    public Guid? ClaimToken { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }
    public string? LastError { get; private set; }
    public string? ExternalMessageId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Claim(
        Guid claimToken,
        DateTimeOffset leaseUntil,
        DateTimeOffset now)
    {
        ValidateId(claimToken, nameof(claimToken));
        ValidateChangeTime(now);
        ValidateLeaseUntil(leaseUntil, now);
        ValidateClaimAvailability(claimToken, now);

        var nextAttemptCount = checked(AttemptCount + 1);

        Status = DeliveryStatus.Processing;
        ClaimToken = claimToken;
        LeaseUntil = leaseUntil;
        NextAttemptAt = null;
        AttemptCount = nextAttemptCount;
        UpdatedAt = now;
    }

    public void MarkSent(
        Guid claimToken,
        DateTimeOffset sentAt,
        DateTimeOffset now,
        string? externalMessageId = null)
    {
        // PostgreSQL хранит timestamptz с точностью до микросекунды.
        var utcTicks = sentAt.UtcTicks;
        var normalizedSentAt = new DateTimeOffset(
            utcTicks - utcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);

        if (IsRepeatedResult(
                claimToken, DeliveryStatus.Sent, now,
                normalizedSentAt, externalMessageId))
            return;

        Status = DeliveryStatus.Sent;
        SentAt = normalizedSentAt;
        ExternalMessageId = externalMessageId;
        LastError = null;
        NextAttemptAt = null;
        LeaseUntil = null;
        UpdatedAt = now;
    }

    public void ScheduleRetry(
        Guid claimToken,
        string error,
        DateTimeOffset nextAttemptAt,
        DateTimeOffset now)
    {
        var normalizedError = ValidateAndNormalizeError(error);
        if (IsRepeatedResult(
                claimToken, DeliveryStatus.RetryScheduled, now, error: normalizedError))
            return;

        ValidateNextAttemptAt(nextAttemptAt, now);

        Status = DeliveryStatus.RetryScheduled;
        LastError = normalizedError;
        NextAttemptAt = nextAttemptAt;

        LeaseUntil = null;
        UpdatedAt = now;
    }

    public void Block(
        Guid claimToken,
        string error,
        DateTimeOffset now)
    {
        var normalizedError = ValidateAndNormalizeError(error);
        if (IsRepeatedResult(
                claimToken, DeliveryStatus.Blocked, now, error: normalizedError))
            return;

        Status = DeliveryStatus.Blocked;
        LastError = normalizedError;
        NextAttemptAt = null;

        LeaseUntil = null;
        UpdatedAt = now;
    }

    public void Resume(DateTimeOffset now)
    {
        ValidateChangeTime(now);
        ValidateResumeState();

        Status = DeliveryStatus.Pending;
        NextAttemptAt = now;
        LastError = null;
        ClearClaim();
        UpdatedAt = now;
    }

    public void Cancel(DateTimeOffset now)
    {
        ValidateChangeTime(now);

        if (Status == DeliveryStatus.Cancelled)
            return;

        ValidateCancellationState();

        Status = DeliveryStatus.Cancelled;
        NextAttemptAt = null;

        ClearClaim();
        UpdatedAt = now;
    }

    private bool IsRepeatedResult(
        Guid claimToken,
        DeliveryStatus resultStatus,
        DateTimeOffset now,
        DateTimeOffset? sentAt = null,
        string? externalMessageId = null,
        string? error = null)
    {
        ValidateId(claimToken, nameof(claimToken));
        ValidateClaimToken(claimToken);

        // Уже сохранённый результат распознаётся до проверки срока захвата.
        // Его повтор не изменяет время обновления и срок хранения истории.
        if (Status is DeliveryStatus.Sent
            or DeliveryStatus.RetryScheduled
            or DeliveryStatus.Blocked)
        {
            ValidateRepeatedResult(resultStatus, sentAt, externalMessageId, error);
            return true;
        }

        ValidateActiveLease(now);

        return false;
    }

    private void ValidateRepeatedResult(
        DeliveryStatus resultStatus,
        DateTimeOffset? sentAt,
        string? externalMessageId,
        string? error)
    {
        var matches = Status == resultStatus
                      && (Status == DeliveryStatus.Sent
                          ? SentAt == sentAt && ExternalMessageId == externalMessageId
                          : LastError == error);

        if (!matches)
            throw new DomainRuleException(
                DomainError.DeliveryResultConflict,
                "Для этой попытки уже сохранён другой результат.");
    }

    private void ClearClaim()
    {
        ClaimToken = null;
        LeaseUntil = null;
    }

    private void ValidateChangeTime(DateTimeOffset now)
    {
        if (now < UpdatedAt)
            throw new ArgumentException(
                "Время операции не может быть раньше предыдущего изменения.",
                nameof(now));
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор не должен быть пустым.",
                parameterName);
    }

    private static string ValidateAndNormalizeError(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
            throw new ArgumentException(
                "Описание ошибки не должно быть пустым.",
                nameof(error));

        var normalizedError = error.Trim();

        if (normalizedError.Length > 1000)
            throw new ArgumentException(
                "Описание ошибки не должно быть длиннее 1000 символов.",
                nameof(error));

        return normalizedError;
    }

    private static void ValidateChannelTypeSnapshot(ChannelType channelTypeSnapshot)
    {
        if (!Enum.IsDefined(channelTypeSnapshot))
            throw new ArgumentOutOfRangeException(
                nameof(channelTypeSnapshot),
                channelTypeSnapshot,
                "Указан неизвестный тип канала.");
    }

    private static void ValidateLeaseUntil(DateTimeOffset leaseUntil, DateTimeOffset now)
    {
        if (leaseUntil <= now)
            throw new ArgumentException(
                "Срок захвата должен заканчиваться позже текущего времени.",
                nameof(leaseUntil));
    }

    private void ValidateClaimAvailability(Guid claimToken, DateTimeOffset now)
    {
        var isReady =
            Status is DeliveryStatus.Pending
                or DeliveryStatus.RetryScheduled
            && NextAttemptAt.HasValue
            && NextAttemptAt.Value <= now;

        var isLeaseExpired =
            Status == DeliveryStatus.Processing
            && LeaseUntil.HasValue
            && LeaseUntil.Value <= now;

        if (!isReady && !isLeaseExpired)
            throw new DomainRuleException(
                DomainError.InvalidDeliveryState,
                "Доставка пока недоступна для захвата.");

        if (ClaimToken == claimToken)
            throw new ArgumentException(
                "Для нового захвата нужен новый токен.",
                nameof(claimToken));
    }

    private static void ValidateNextAttemptAt(DateTimeOffset nextAttemptAt, DateTimeOffset now)
    {
        if (nextAttemptAt <= now)
            throw new ArgumentException(
                "Повторная попытка должна быть назначена на будущее.",
                nameof(nextAttemptAt));
    }

    private void ValidateResumeState()
    {
        if (Status != DeliveryStatus.Blocked)
            throw new DomainRuleException(
                DomainError.InvalidDeliveryState,
                "Возобновить можно только заблокированную доставку.");
    }

    private void ValidateCancellationState()
    {
        if (Status != DeliveryStatus.Blocked)
            throw new DomainRuleException(
                DomainError.InvalidDeliveryState,
                "Отменить можно только заблокированную доставку.");
    }

    private void ValidateClaimToken(Guid claimToken)
    {
        if (ClaimToken != claimToken)
            throw new DomainRuleException(
                DomainError.DeliveryClaimMismatch,
                "Токен захвата не соответствует текущему.");
    }

    private void ValidateActiveLease(DateTimeOffset now)
    {
        if (Status != DeliveryStatus.Processing)
            throw new DomainRuleException(
                DomainError.InvalidDeliveryState,
                "Доставка не находится в обработке.");

        ValidateChangeTime(now);

        if (!LeaseUntil.HasValue || LeaseUntil.Value <= now)
            throw new DomainRuleException(
                DomainError.DeliveryClaimExpired,
                "Срок захвата доставки истёк.");
    }
}

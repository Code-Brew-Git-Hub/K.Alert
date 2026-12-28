using ReminderService.Application.Errors;

namespace ReminderService.Application.Deliveries;

public sealed record ReportDeliveryResultCommand(
    Guid DeliveryId,
    Guid ClaimToken,
    DeliveryOutcome Outcome,
    DateTimeOffset? SentAt = null,
    string? ExternalMessageId = null,
    DeliveryFailure? Error = null,
    int? RetryAfterSeconds = null)
{
    internal void Validate()
    {
        if (DeliveryId == Guid.Empty)
            throw new ApplicationValidationException("deliveryId", "Укажите идентификатор доставки.");
        if (ClaimToken == Guid.Empty)
            throw new ApplicationValidationException("claimToken", "Укажите токен захвата.");
        if (!Enum.IsDefined(Outcome))
            throw new ApplicationValidationException("outcome", "Неизвестный исход доставки.");

        if (Outcome == DeliveryOutcome.Sent)
        {
            if (!SentAt.HasValue || SentAt.Value.Offset != TimeSpan.Zero)
                throw new ApplicationValidationException("sentAt", "Укажите время подтверждения в UTC.");
            if (Error is not null)
                throw new ApplicationValidationException("error", "Для успешной доставки ошибка не передаётся.");
            if (RetryAfterSeconds.HasValue)
                throw new ApplicationValidationException("retryAfterSeconds",
                    "Для успешной доставки задержка не передаётся.");
            return;
        }

        if (SentAt.HasValue)
            throw new ApplicationValidationException("sentAt", "Время подтверждения передаётся для Sent.");
        if (ExternalMessageId is not null)
            throw new ApplicationValidationException("externalMessageId",
                "Идентификатор сообщения передаётся для Sent.");
        if (Error is null)
            throw new ApplicationValidationException("error", "Укажите причину неудачной доставки.");
        if (string.IsNullOrWhiteSpace(Error.Code) || Error.Code.Length > 100)
            throw new ApplicationValidationException("error.code", "Код ошибки должен содержать от 1 до 100 символов.");
        if (string.IsNullOrWhiteSpace(Error.Message) || Error.Message.Trim().Length > 1000)
            throw new ApplicationValidationException("error.message",
                "Описание ошибки должно содержать от 1 до 1000 символов.");
        if (RetryAfterSeconds <= 0)
            throw new ApplicationValidationException("retryAfterSeconds",
                "Задержка должна быть положительным числом секунд.");
        if (Outcome == DeliveryOutcome.Blocked && RetryAfterSeconds.HasValue)
            throw new ApplicationValidationException("retryAfterSeconds", "Для Blocked задержка не передаётся.");
    }
}

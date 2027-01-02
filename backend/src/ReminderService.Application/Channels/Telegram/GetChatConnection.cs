using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels.Telegram;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;
using ReminderService.Domain.Entities;

namespace ReminderService.Application.Channels.Telegram;

public sealed class GetChatConnection(
    ITelegramChatConnectionRequestRepository requests,
    TeamAccessService teamAccess,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task<ChatConnectionDetails> ExecuteAsync(
        Guid teamId, Guid requestId, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        ChatConnectionAccess.ValidateIds(teamId, requestId);
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async ct =>
        {
            await teamAccess.RequireOwnerAsync(teamId, currentUserId, ct);
            var request = await requests.GetForTeamUpdateAsync(teamId, requestId, ct)
                          ?? throw ChatConnectionAccess.NotFound();
            ChatConnectionAccess.RequireInitiator(request, currentUserId);
            return ChatConnectionDetails.From(request, timeProvider.GetUtcNow());
        }, cancellationToken);
    }
}

internal static class ChatConnectionAccess
{
    internal static void ValidateIds(Guid teamId, Guid requestId)
    {
        if (teamId == Guid.Empty)
            throw new ApplicationValidationException("teamId", "Укажите идентификатор команды.");
        if (requestId == Guid.Empty)
            throw new ApplicationValidationException("requestId", "Укажите идентификатор запроса подключения.");
    }

    internal static void RequireInitiator(TelegramChatConnectionRequest request, Guid currentUserId)
    {
        if (request.CreatedByUserId != currentUserId)
            throw new ApplicationErrorException(ApplicationError.Forbidden,
                "Действие доступно инициатору подключения.");
    }

    internal static ApplicationErrorException NotFound()
    {
        return new ApplicationErrorException(ApplicationError.ConnectionRequestNotFound,
            "Запрос подключения не найден.");
    }
}

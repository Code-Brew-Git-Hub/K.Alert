using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence.Channels.Telegram;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Channels.Telegram;

internal sealed class TelegramChatConnectionRequestRepository(ReminderServiceDbContext dbContext)
    : ITelegramChatConnectionRequestRepository
{
    public async Task AddAsync(TelegramChatConnectionRequest request, CancellationToken cancellationToken)
    {
        await dbContext.TelegramChatConnectionRequests.AddAsync(request, cancellationToken);
    }

    public async Task<TelegramChatConnectionRequest?> GetForTeamUpdateAsync(
        Guid teamId, Guid requestId, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        var rows = await dbContext.TelegramChatConnectionRequests
            .FromSql($"""
                      SELECT * FROM telegram_chat_connection_requests
                      WHERE team_id = {teamId} AND id = {requestId}
                      FOR UPDATE
                      """)
            .ToListAsync(cancellationToken);
        return rows.SingleOrDefault();
    }

    public async Task<TelegramChatConnectionRequest?> GetByTokenHashForUpdateAsync(
        string tokenHash, CancellationToken cancellationToken)
    {
        dbContext.RequireTransaction();
        var rows = await dbContext.TelegramChatConnectionRequests
            .FromSql($"SELECT * FROM telegram_chat_connection_requests WHERE token_hash = {tokenHash} FOR UPDATE")
            .ToListAsync(cancellationToken);
        return rows.SingleOrDefault();
    }
}

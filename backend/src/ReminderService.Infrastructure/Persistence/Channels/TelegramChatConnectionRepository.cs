using Microsoft.EntityFrameworkCore;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Channels;

internal sealed class TelegramChatConnectionRepository(ReminderServiceDbContext dbContext)
    : ITelegramChatConnectionRepository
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

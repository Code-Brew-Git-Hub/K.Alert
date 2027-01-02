using System.Buffers.Binary;
using System.Security.Cryptography;
using Npgsql;
using ReminderService.Application.Abstractions.Persistence.Channels.Telegram;

namespace ReminderService.Infrastructure.Persistence.Channels.Telegram;

internal sealed class TelegramConfirmationLock : ITelegramConfirmationLock
{
    private readonly string connectionString;

    public TelegramConfirmationLock(string connectionString)
    {
        // This session stays open across two EF transactions and the Telegram call.
        // Closing the physical connection releases the lock, without occupying the EF connection pool.
        this.connectionString = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Pooling = false,
            Multiplexing = false,
            Enlist = false
        }.ConnectionString;
    }

    public async Task<T> RunAsync<T>(Guid requestId, Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var command = new NpgsqlCommand("SELECT pg_advisory_lock(@key)", connection))
        {
            command.Parameters.AddWithValue("key", GetKey(requestId));
            command.CommandTimeout = 0;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return await action(cancellationToken);
    }

    // Cleanup must use this same key with pg_try_advisory_xact_lock.
    internal static long GetKey(Guid requestId)
    {
        Span<byte> id = stackalloc byte[16];
        requestId.TryWriteBytes(id);
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(id, hash);
        return BinaryPrimitives.ReadInt64BigEndian(hash);
    }
}

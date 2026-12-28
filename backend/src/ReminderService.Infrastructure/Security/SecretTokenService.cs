using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using ReminderService.Application.Abstractions.Security;

namespace ReminderService.Infrastructure.Security;

internal sealed class SecretTokenService : ISecretTokenService
{
    public string GenerateToken()
    {
        Span<byte> bytes = stackalloc byte[SecretTokenFormat.ByteLength];
        RandomNumberGenerator.Fill(bytes);
        return Base64Url.EncodeToString(bytes);
    }

    public string HashToken(string token)
    {
        ArgumentNullException.ThrowIfNull(token);

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(hash);
    }
}

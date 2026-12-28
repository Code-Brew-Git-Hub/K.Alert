using System.Security.Cryptography;
using ReminderService.Application.Abstractions.Security;

namespace ReminderService.Infrastructure.Security;

internal sealed class PasswordHasher : IPasswordHasher
{
    private const string Prefix = "pbkdf2-sha512-v1$";
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 220_000;

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        Span<byte> payload = stackalloc byte[SaltSize + HashSize];
        RandomNumberGenerator.Fill(payload[..SaltSize]);
        Derive(password, payload[..SaltSize], payload[SaltSize..]);
        return Prefix + Convert.ToBase64String(payload);
    }

    public bool Verify(string password, string? passwordHash)
    {
        ArgumentNullException.ThrowIfNull(password);

        Span<byte> payload = stackalloc byte[SaltSize + HashSize];
        var isValid = passwordHash is not null
                      && passwordHash.StartsWith(Prefix, StringComparison.Ordinal)
                      && Convert.TryFromBase64Chars(passwordHash.AsSpan(Prefix.Length), payload, out var written)
                      && written == payload.Length;

        // Missing and malformed hashes still incur the same key derivation cost.
        if (!isValid)
            payload.Clear();

        Span<byte> calculated = stackalloc byte[HashSize];
        Derive(password, payload[..SaltSize], calculated);
        return CryptographicOperations.FixedTimeEquals(calculated, payload[SaltSize..]) && isValid;
    }

    private static void Derive(string password, ReadOnlySpan<byte> salt, Span<byte> destination)
    {
        Rfc2898DeriveBytes.Pbkdf2(password, salt, destination, Iterations, HashAlgorithmName.SHA512);
    }
}

using System.Buffers.Text;
using ReminderService.Application.Errors;

namespace ReminderService.Application.Abstractions.Security;

public static class SecretTokenFormat
{
    public const int ByteLength = 32;
    private static readonly int EncodedLength = Base64Url.GetEncodedLength(ByteLength);

    internal static void Validate(string token)
    {
        if (!IsValid(token))
            throw new ApplicationValidationException("token", "Некорректный формат секретного токена.");
    }

    public static bool IsValid(string? token)
    {
        return token is not null
               && token.Length == EncodedLength
               && Base64Url.IsValid(token.AsSpan(), out var decodedLength)
               && decodedLength == ByteLength;
    }
}

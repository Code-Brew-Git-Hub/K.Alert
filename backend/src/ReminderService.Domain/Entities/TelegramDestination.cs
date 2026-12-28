using System.Globalization;
using System.Text.Json;

namespace ReminderService.Domain.Entities;

internal static class TelegramDestination
{
    internal static void Validate(string value, string parameterName)
    {
        const string message = "Назначение Telegram должно быть JSON-объектом с chatId группового чата в виде строки.";

        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException(message, parameterName);

        try
        {
            using var document = JsonDocument.Parse(value);
            var root = document.RootElement;

            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("chatId", out var chatId)
                && chatId.ValueKind == JsonValueKind.String
                && long.TryParse(chatId.GetString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture,
                    out var id)
                && id < 0)
                return;
        }
        catch (JsonException exception)
        {
            throw new ArgumentException(message, parameterName, exception);
        }

        throw new ArgumentException(message, parameterName);
    }
}

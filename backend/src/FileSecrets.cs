using Microsoft.Extensions.Configuration;

namespace ReminderService;

internal static class FileSecrets
{
    internal static void Load(IConfiguration config, params string[] names)
    {
        foreach (var name in names)
        {
            if (config[name + "File"] is not { } path)
                continue;

            var value = File.ReadAllText(path).Trim();
            if (value.Length == 0 && name != "DeliveryWorker:PreviousServiceKey")
                throw new InvalidOperationException($"Empty secret for {name}.");
            config[name] = value;
        }
    }
}

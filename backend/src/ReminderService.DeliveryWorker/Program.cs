using Microsoft.Extensions.Options;

namespace ReminderService.DeliveryWorker;

public static class Program
{
    public static int Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        FileSecrets.Load(builder.Configuration, "DeliveryWorker:ServiceKey", "Telegram:BotToken");
        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(95));
        builder.Services.AddDeliveryWorker(builder.Configuration);

        using var host = builder.Build();
        try
        {
            host.Run();
            return 0;
        }
        catch (OptionsValidationException)
        {
            // The host logs configuration validation failures during startup.
            return 1;
        }
    }
}

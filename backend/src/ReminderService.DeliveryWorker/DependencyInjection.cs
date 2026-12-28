using System.Buffers.Text;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Options;

namespace ReminderService.DeliveryWorker;

internal static class DependencyInjection
{
    internal const string DeliveryApiClientName = "DeliveryApi";
    internal const string TelegramClientName = "Telegram";

    public static IServiceCollection AddDeliveryWorker(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DeliveryWorkerOptions>()
            .Bind(configuration.GetSection("DeliveryWorker"))
            .Validate(options => IsApiBaseAddressValid(options.ApiBaseAddress),
                "Set DeliveryWorker:ApiBaseAddress to an absolute HTTPS URL without user info, a query or a fragment.")
            .Validate(options => options.ServiceKey is { Length: 43 } key && Base64Url.IsValid(key),
                "Set DeliveryWorker:ServiceKey to a 43-character Base64url key.")
            .Validate(options => options.MaxConcurrency is >= 1 and <= 10,
                "Set DeliveryWorker:MaxConcurrency to a value from 1 to 10.")
            .Validate(options => options.HasValidTiming(),
                "Use positive DeliveryWorker timings, at most 60 seconds for Telegram and 15 seconds for a result. Both timeouts plus the safety margin must fit within the minimum lease remaining.")
            .ValidateOnStart();

        services.AddOptions<TelegramOptions>()
            .Bind(configuration.GetSection("Telegram"))
            .Validate(options => !string.IsNullOrWhiteSpace(options.BotToken), "Set Telegram:BotToken.")
            .ValidateOnStart();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<DeliveryApiClient>();
        services.AddSingleton<DeliveryProcessor>();
        services.AddHostedService<DeliveryPoller>();
        services.AddSingleton<TelegramSender>();

        services.AddHttpClient(DeliveryApiClientName, (provider, client) =>
            {
                var options = provider.GetRequiredService<IOptions<DeliveryWorkerOptions>>().Value;
                client.BaseAddress = new Uri(options.ApiBaseAddress.Trim().TrimEnd('/') + "/");
                client.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", options.ServiceKey);
                // Claim and result calls have separate per-request deadlines.
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .ConfigurePrimaryHttpMessageHandler(() =>
            {
                var handler = CreateHttpHandler();
                if (configuration["DeliveryWorker:CaFile"] is { } path)
                    handler.SslOptions.CertificateChainPolicy = new X509ChainPolicy
                    {
                        TrustMode = X509ChainTrustMode.CustomRootTrust,
                        CustomTrustStore = { X509Certificate2.CreateFromPem(File.ReadAllText(path)) },
                        RevocationMode = X509RevocationMode.NoCheck,
                        ApplicationPolicy = { new Oid("1.3.6.1.5.5.7.3.1") }
                    };
                return handler;
            })
            .RemoveAllLoggers();

        services.AddHttpClient(TelegramClientName, (provider, client) =>
            {
                var options = provider.GetRequiredService<IOptions<DeliveryWorkerOptions>>().Value;
                client.BaseAddress = new Uri("https://api.telegram.org/");
                client.Timeout = options.TelegramSendTimeout;
            })
            .ConfigurePrimaryHttpMessageHandler(CreateHttpHandler)
            .RemoveAllLoggers();

        return services;
    }

    private static bool IsApiBaseAddressValid(string value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var address)
               && address.Scheme == Uri.UriSchemeHttps
               && address.Host.Length != 0
               && address.UserInfo.Length == 0
               && address.Query.Length == 0
               && address.Fragment.Length == 0;
    }

    private static SocketsHttpHandler CreateHttpHandler()
    {
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            ActivityHeadersPropagator = null
        };
    }
}

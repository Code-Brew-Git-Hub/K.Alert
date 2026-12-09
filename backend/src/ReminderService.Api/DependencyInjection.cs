using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using ReminderService.Api.Auth;
using ReminderService.Api.Channels;
using ReminderService.Api.Http;
using ReminderService.Application.Abstractions.Telegram;

namespace ReminderService.Api;

internal static class DependencyInjection
{
    public static void AddHttpApi(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddControllers()
            .ConfigureApiBehaviorOptions(options =>
            {
                options.SuppressMapClientErrors = true;
                options.InvalidModelStateResponseFactory = ApiResponse.InvalidModelState;
            });

        services.AddAuthentication(SessionAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(SessionAuthenticationHandler.SchemeName,
                _ => { });
        services.AddAuthorization();

        var protection = services.AddDataProtection().SetApplicationName("K.Alert");
        var keyRingPath = builder.Configuration["DataProtection:KeyRingPath"];
        if (!string.IsNullOrWhiteSpace(keyRingPath))
            protection.PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));
        else if (!builder.Environment.IsDevelopment())
            throw new InvalidOperationException("Set DataProtection:KeyRingPath to the shared persistent key directory.");

        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-Token";
            options.SuppressReadingTokenFromFormBody = true;
            options.Cookie.Name = "__Host-kalert-csrf";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
        services.AddScoped<ValidateCsrfFilter>();

        services.AddHttpClient<ITelegramConnectionProbe, TelegramConnectionProbe>(client =>
            {
                client.BaseAddress = new Uri("https://api.telegram.org/");
                client.Timeout = TimeSpan.FromSeconds(15);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();
    }
}

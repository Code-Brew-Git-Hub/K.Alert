using System.Buffers.Text;
using Npgsql;
using ReminderService.Api.Auth;
using ReminderService.Api.Http;
using ReminderService.Application;
using ReminderService.Application.Channels.Telegram;
using ReminderService.Application.Teams.Invitations;
using ReminderService.Infrastructure;

namespace ReminderService.Api;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var config = builder.Configuration;
        FileSecrets.Load(config, "Database:Password");
        var connectionString = builder.Configuration.GetConnectionString("ReminderService")
                               ?? throw new InvalidOperationException("Set ConnectionStrings:ReminderService.");

        if (config["Database:Password"] is { } password)
            connectionString = new NpgsqlConnectionStringBuilder(connectionString)
                { Password = password }.ConnectionString;

        if (args is ["--migrate"])
        {
            Infrastructure.DependencyInjection.MigrateAsync(connectionString).GetAwaiter().GetResult();
            return;
        }

        FileSecrets.Load(config, "DeliveryWorker:ServiceKey", "DeliveryWorker:PreviousServiceKey",
            "Telegram:BotToken", "Telegram:WebhookSecret");
        builder.Services.AddInfrastructure(connectionString, config.GetValue<int?>("PasswordHashing:IterationCount"));
        builder.Services.AddApplication();
        builder.Services.AddSingleton(provider =>
            CreateInvitationLinkOptions(provider.GetRequiredService<IConfiguration>()));
        builder.Services.AddSingleton(provider => new TelegramConnectionOptions(
            provider.GetRequiredService<IConfiguration>()["Telegram:BotUsername"]
            ?? throw new InvalidOperationException("Set Telegram:BotUsername.")));
        builder.AddHttpApi();

        var app = builder.Build();
        app.UseMiddleware<ApiExceptionMiddleware>();
        if (config.GetValue<int?>("InternalPort") is { } port)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
            foreach (var name in new[] { "DeliveryWorker:ServiceKey", "DeliveryWorker:PreviousServiceKey" })
            {
                var key = config[name];
                if (name.EndsWith("PreviousServiceKey", StringComparison.Ordinal) && string.IsNullOrEmpty(key))
                    continue;
                if (key is not { Length: 43 } || !Base64Url.IsValid(key))
                    throw new InvalidOperationException($"Invalid {name}.");
            }

            app.UseRouting();
            app.Use(async (context, next) =>
            {
                var internalOnly = context.GetEndpoint()?.Metadata.GetMetadata<DeliveryWorkerOnlyAttribute>() != null;
                var readiness = context.GetEndpoint()?.Metadata.GetMetadata<IEndpointNameMetadata>()
                    ?.EndpointName == "Readiness";
                if (!readiness && internalOnly != (context.Connection.LocalPort == port))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }

                await next(context);
            });
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapGet("/health/live", () => Results.Ok());
        app.MapGet("/health/ready", async (CancellationToken cancellation) =>
        {
            await using var db = new NpgsqlConnection(connectionString);
            await db.OpenAsync(cancellation);
            await using var command = new NpgsqlCommand("SELECT 1 FROM deliveries LIMIT 1", db);
            await command.ExecuteScalarAsync(cancellation);
            return Results.Ok();
        }).WithName("Readiness");
        app.Run();
    }

    private static InvitationLinkOptions CreateInvitationLinkOptions(IConfiguration configuration)
    {
        var value = configuration["Invitations:ApplicationBaseUri"];
        if (!Uri.TryCreate(value, UriKind.Absolute, out var address) || address.UserInfo.Length != 0)
            throw new InvalidOperationException("Set Invitations:ApplicationBaseUri to the public frontend URL.");

        return new InvitationLinkOptions(address);
    }
}

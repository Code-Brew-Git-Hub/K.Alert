using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Application.Abstractions.Persistence.Channels.Telegram;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Infrastructure.Persistence;
using ReminderService.Infrastructure.Persistence.Channels;
using ReminderService.Infrastructure.Persistence.Channels.Telegram;
using ReminderService.Infrastructure.Persistence.Deliveries;
using ReminderService.Infrastructure.Persistence.Reminders;
using ReminderService.Infrastructure.Persistence.Teams;
using ReminderService.Infrastructure.Persistence.Users;
using ReminderService.Infrastructure.Security;

namespace ReminderService.Infrastructure;

public static class DependencyInjection
{
    public static async Task MigrateAsync(string connectionString)
    {
        var options = new DbContextOptionsBuilder<ReminderServiceDbContext>().UseNpgsql(connectionString);
        await using var db = new ReminderServiceDbContext(options.Options);
        await db.Database.MigrateAsync();
    }

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        int? passwordHashIterations = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        const int minimumIterations = 220_000;
        var iterations = passwordHashIterations ?? minimumIterations;
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, minimumIterations, nameof(passwordHashIterations));

        services.AddDbContext<ReminderServiceDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<ITransactionRunner, TransactionRunner>();
        services.AddScoped<IUserAuthStore, UserAuthStore>();
        services.AddScoped<IUserSessionRepository, UserSessionRepository>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<ITeamReader, TeamReader>();
        services.AddScoped<ITeamMemberRepository, TeamMemberRepository>();
        services.AddScoped<ITeamMemberReader, TeamMemberReader>();
        services.AddScoped<IInvitationRepository, InvitationRepository>();
        services.AddScoped<IDeliveryChannelRepository, DeliveryChannelRepository>();
        services.AddScoped<ITelegramChannelReader, TelegramChannelReader>();
        services.AddScoped<ITelegramChatConnectionRequestRepository, TelegramChatConnectionRequestRepository>();
        services.AddScoped<IReminderReader, ReminderReader>();
        services.AddScoped<IReminderRepository, ReminderRepository>();
        services.AddScoped<IOccurrenceRepository, OccurrenceRepository>();
        services.AddScoped<IOccurrenceHistoryReader, OccurrenceHistoryReader>();
        services.AddScoped<IMaintenanceStore, MaintenanceStore>();
        services.AddScoped<IDeliveryRepository, DeliveryRepository>();
        services.AddSingleton<ITelegramConfirmationLock>(_ => new TelegramConfirmationLock(connectionString));

        services.Configure<PasswordHasherOptions>(options => options.IterationCount = iterations);
        services.AddSingleton<IPasswordHasher<object>, PasswordHasher<object>>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ISecretTokenService, SecretTokenService>();

        return services;
    }
}

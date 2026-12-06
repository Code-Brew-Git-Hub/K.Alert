using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Infrastructure.Persistence;
using ReminderService.Infrastructure.Persistence.Teams;
using ReminderService.Infrastructure.Persistence.Users;
using ReminderService.Infrastructure.Security;

namespace ReminderService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<ReminderServiceDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<ITransactionRunner, TransactionRunner>();
        services.AddScoped<IUserAuthStore, UserAuthStore>();
        services.AddScoped<IUserSessionRepository, UserSessionRepository>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<ITeamReader, TeamReader>();
        services.AddScoped<ITeamMemberRepository, TeamMemberRepository>();
        services.AddScoped<ITeamMemberReader, TeamMemberReader>();
        services.AddScoped<IInvitationRepository, InvitationRepository>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ISecretTokenService, SecretTokenService>();

        return services;
    }
}

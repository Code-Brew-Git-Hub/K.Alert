using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Infrastructure.Persistence;

namespace ReminderService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<ReminderServiceDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<ITransactionRunner, TransactionRunner>();
        return services;
    }
}

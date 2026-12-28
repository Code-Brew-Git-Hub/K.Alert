using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ReminderService.Infrastructure.Persistence;

internal sealed class ReminderServiceDbContextFactory : IDesignTimeDbContextFactory<ReminderServiceDbContext>
{
    public ReminderServiceDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__ReminderService");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Set ConnectionStrings__ReminderService before running EF Core tooling.");

        var options = new DbContextOptionsBuilder<ReminderServiceDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new ReminderServiceDbContext(options);
    }
}

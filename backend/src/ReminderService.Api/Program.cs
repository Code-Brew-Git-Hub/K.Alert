using ReminderService.Infrastructure;

namespace ReminderService.Api;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var connectionString = builder.Configuration.GetConnectionString("ReminderService")
            ?? throw new InvalidOperationException("Set ConnectionStrings:ReminderService.");

        builder.Services.AddInfrastructure(connectionString);
        builder.Services.AddApplication(builder.Configuration);
        builder.Services.AddControllers();

        var app = builder.Build();
        app.MapControllers();
        app.Run();
    }
}

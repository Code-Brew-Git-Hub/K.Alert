using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ReminderService.Domain.Entities;
using ReminderService.Infrastructure.Persistence.Configurations;

namespace ReminderService.Infrastructure.Persistence;

internal sealed class ReminderServiceDbContext(DbContextOptions<ReminderServiceDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<TeamInvitation> TeamInvitations => Set<TeamInvitation>();
    public DbSet<DeliveryChannel> DeliveryChannels => Set<DeliveryChannel>();
    public DbSet<TelegramChatConnectionRequest> TelegramChatConnectionRequests => Set<TelegramChatConnectionRequest>();
    public DbSet<Reminder> Reminders => Set<Reminder>();
    public DbSet<ReminderOccurrence> ReminderOccurrences => Set<ReminderOccurrence>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();

    internal void RequireTransaction()
    {
        if (Database.CurrentTransaction is null)
            throw new InvalidOperationException("Row locking requires an active transaction.");
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasCollation(
            UserAccountConfiguration.EmailCollation,
            locale: "und-u-ks-level2",
            provider: "icu",
            deterministic: false);

        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new UserAccountConfiguration());
        modelBuilder.ApplyConfiguration(new UserSessionConfiguration());
        modelBuilder.ApplyConfiguration(new TeamConfiguration());
        modelBuilder.ApplyConfiguration(new TeamMemberConfiguration());
        modelBuilder.ApplyConfiguration(new TeamInvitationConfiguration());
        modelBuilder.ApplyConfiguration(new DeliveryChannelConfiguration());
        modelBuilder.ApplyConfiguration(new TelegramChatConnectionRequestConfiguration());
        modelBuilder.ApplyConfiguration(new ReminderConfiguration());
        modelBuilder.ApplyConfiguration(new ReminderOccurrenceConfiguration());
        modelBuilder.ApplyConfiguration(new DeliveryConfiguration());
    }

    private sealed class UtcDateTimeOffsetConverter()
        : ValueConverter<DateTimeOffset, DateTimeOffset>(value => value.ToUniversalTime(), value => value)
    {
    }
}

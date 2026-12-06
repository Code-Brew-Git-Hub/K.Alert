using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Configurations;

internal sealed class DeliveryChannelConfiguration : IEntityTypeConfiguration<DeliveryChannel>
{
    internal const string TelegramChatId = "TelegramChatId";

    public void Configure(EntityTypeBuilder<DeliveryChannel> builder)
    {
        builder.ToTable("delivery_channels", table => table.HasCheckConstraint(
            "ck_delivery_channels_telegram_settings",
            """
            type <> 'Telegram' OR COALESCE(
                jsonb_typeof(settings) = 'object'
                AND jsonb_typeof(settings -> 'chatId') = 'string'
                AND telegram_chat_id < 0, false)
            """));
        builder.HasKey(channel => channel.Id);
        builder.Property(channel => channel.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(channel => channel.TeamId).HasColumnName("team_id");
        builder.Property(channel => channel.Name).HasColumnName("name").IsRequired();
        builder.Property(channel => channel.Type).HasColumnName("type").HasConversion<string>();
        builder.Property(channel => channel.Settings).HasColumnName("settings").HasColumnType("jsonb").IsRequired();
        builder.Property(channel => channel.IsEnabled).HasColumnName("is_enabled");
        builder.Property(channel => channel.CreatedAt).HasColumnName("created_at");
        builder.Property(channel => channel.DeletedAt).HasColumnName("deleted_at");
        builder.Property<long?>(TelegramChatId).HasColumnName("telegram_chat_id")
            .HasComputedColumnSql("CASE WHEN type = 'Telegram' THEN (settings ->> 'chatId')::bigint END", stored: true);

        builder.HasOne<Team>().WithMany().HasForeignKey(channel => channel.TeamId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(nameof(DeliveryChannel.TeamId), TelegramChatId)
            .HasDatabaseName("ux_delivery_channels_team_telegram_chat")
            .HasFilter("type = 'Telegram' AND deleted_at IS NULL")
            .IsUnique();
    }
}

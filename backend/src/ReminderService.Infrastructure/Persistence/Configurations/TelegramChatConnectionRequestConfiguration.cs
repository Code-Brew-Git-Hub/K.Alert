using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Configurations;

internal sealed class
    TelegramChatConnectionRequestConfiguration : IEntityTypeConfiguration<TelegramChatConnectionRequest>
{
    public void Configure(EntityTypeBuilder<TelegramChatConnectionRequest> builder)
    {
        builder.ToTable("telegram_chat_connection_requests", table =>
        {
            table.HasCheckConstraint(
                "ck_telegram_connection_chat",
                "(chat_id IS NULL) = (chat_title IS NULL) AND (chat_id IS NULL OR chat_id < 0)");
            table.HasCheckConstraint(
                "ck_telegram_connection_completion",
                "(completed_at IS NULL) = (channel_id IS NULL) AND (completed_at IS NULL OR chat_id IS NOT NULL)");
        });
        builder.HasKey(request => request.Id);
        builder.Property(request => request.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(request => request.TeamId).HasColumnName("team_id");
        builder.Property(request => request.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(request => request.TokenHash).HasColumnName("token_hash").IsRequired();
        builder.Property(request => request.CreatedAt).HasColumnName("created_at");
        builder.Property(request => request.ExpiresAt).HasColumnName("expires_at");
        builder.Property(request => request.ChatId).HasColumnName("chat_id");
        builder.Property(request => request.ChatTitle).HasColumnName("chat_title");
        builder.Property(request => request.CompletedAt).HasColumnName("completed_at");
        builder.Property(request => request.ChannelId).HasColumnName("channel_id");

        builder.HasOne<Team>().WithMany().HasForeignKey(request => request.TeamId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(request => request.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DeliveryChannel>().WithMany().HasForeignKey(request => request.ChannelId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(request => request.TokenHash).HasDatabaseName("ux_telegram_connection_token_hash").IsUnique();
    }
}

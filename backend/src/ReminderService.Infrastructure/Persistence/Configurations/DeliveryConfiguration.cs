using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Configurations;

internal sealed class DeliveryConfiguration : IEntityTypeConfiguration<Delivery>
{
    public void Configure(EntityTypeBuilder<Delivery> builder)
    {
        builder.ToTable("deliveries", table =>
        {
            table.HasCheckConstraint("ck_deliveries_attempt_count",
                "attempt_count >= 0");
            table.HasCheckConstraint("ck_deliveries_state",
                "(status IN ('Pending', 'RetryScheduled') AND next_attempt_at IS NOT NULL) OR (status = 'Processing' AND lease_until IS NOT NULL AND claim_token IS NOT NULL) OR (status = 'Sent' AND sent_at IS NOT NULL) OR status IN ('Blocked', 'Cancelled')");
        });
        builder.HasKey(delivery => delivery.Id);
        builder.Property(delivery => delivery.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(delivery => delivery.OccurrenceId).HasColumnName("occurrence_id");
        builder.Property(delivery => delivery.ChannelId).HasColumnName("channel_id");
        builder.Property(delivery => delivery.ChannelTypeSnapshot).HasColumnName("channel_type_snapshot")
            .HasConversion<string>();
        builder.Property(delivery => delivery.DestinationSnapshot).HasColumnName("destination_snapshot")
            .HasColumnType("jsonb").IsRequired();
        builder.Property(delivery => delivery.Status).HasColumnName("status").HasConversion<string>();
        builder.Property(delivery => delivery.AttemptCount).HasColumnName("attempt_count");
        builder.Property(delivery => delivery.NextAttemptAt).HasColumnName("next_attempt_at");
        builder.Property(delivery => delivery.LeaseUntil).HasColumnName("lease_until");
        builder.Property(delivery => delivery.ClaimToken).HasColumnName("claim_token");
        builder.Property(delivery => delivery.SentAt).HasColumnName("sent_at");
        builder.Property(delivery => delivery.LastError).HasColumnName("last_error");
        builder.Property(delivery => delivery.ExternalMessageId).HasColumnName("external_message_id");
        builder.Property(delivery => delivery.CreatedAt).HasColumnName("created_at");
        builder.Property(delivery => delivery.UpdatedAt).HasColumnName("updated_at");

        builder.HasOne<ReminderOccurrence>().WithMany().HasForeignKey(delivery => delivery.OccurrenceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DeliveryChannel>().WithMany().HasForeignKey(delivery => delivery.ChannelId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(delivery => new { delivery.OccurrenceId, delivery.ChannelId })
            .HasDatabaseName("ux_deliveries_occurrence_channel").IsUnique();
    }
}

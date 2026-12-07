using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Configurations;

internal sealed class ReminderOccurrenceConfiguration : IEntityTypeConfiguration<ReminderOccurrence>
{
    public void Configure(EntityTypeBuilder<ReminderOccurrence> builder)
    {
        builder.ToTable("reminder_occurrences");
        builder.HasKey(occurrence => occurrence.Id);
        builder.Property(occurrence => occurrence.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(occurrence => occurrence.ReminderId).HasColumnName("reminder_id");
        builder.Property(occurrence => occurrence.ScheduledAt).HasColumnName("scheduled_at");
        builder.Property(occurrence => occurrence.TitleSnapshot).HasColumnName("title_snapshot");
        builder.Property(occurrence => occurrence.TextSnapshot).HasColumnName("text_snapshot");
        builder.Property(occurrence => occurrence.CreatedAt).HasColumnName("created_at");

        builder.HasOne<Reminder>().WithMany().HasForeignKey(occurrence => occurrence.ReminderId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(occurrence => new { occurrence.ReminderId, occurrence.ScheduledAt })
            .HasDatabaseName("ux_reminder_occurrences_reminder_schedule").IsUnique();
    }
}

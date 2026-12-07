using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Configurations;

internal sealed class ReminderConfiguration : IEntityTypeConfiguration<Reminder>
{
    public void Configure(EntityTypeBuilder<Reminder> builder)
    {
        builder.ToTable("reminders", table =>
        {
            table.HasCheckConstraint("ck_reminders_repeat",
                "(repeat_unit = 'None' AND repeat_interval IS NULL) OR (repeat_unit IN ('Day', 'Week', 'Month', 'Year') AND repeat_interval IS NOT NULL AND repeat_interval >= 1)");
            table.HasCheckConstraint("ck_reminders_end_date",
                "end_local_date IS NULL OR end_local_date >= start_local_date");
            table.HasCheckConstraint("ck_reminders_status",
                "(status = 'Active' AND next_occurrence_at IS NOT NULL) OR (status IN ('Paused', 'Completed', 'Deleted') AND next_occurrence_at IS NULL)");
            table.HasCheckConstraint("ck_reminders_version",
                "version >= 1");
        });
        builder.HasKey(reminder => reminder.Id);
        builder.Property(reminder => reminder.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(reminder => reminder.TeamId).HasColumnName("team_id");
        builder.Property(reminder => reminder.Title).HasColumnName("title");
        builder.Property(reminder => reminder.Text).HasColumnName("text");
        builder.Property(reminder => reminder.StartLocalDate).HasColumnName("start_local_date");
        builder.Property(reminder => reminder.LocalTime).HasColumnName("local_time");
        builder.Property(reminder => reminder.TimeZoneId).HasColumnName("time_zone_id");
        builder.Property(reminder => reminder.RepeatUnit).HasColumnName("repeat_unit").HasConversion<string>();
        builder.Property(reminder => reminder.RepeatInterval).HasColumnName("repeat_interval");
        builder.Property(reminder => reminder.EndLocalDate).HasColumnName("end_local_date");
        builder.Property(reminder => reminder.NextOccurrenceAt).HasColumnName("next_occurrence_at");
        builder.Property(reminder => reminder.Status).HasColumnName("status").HasConversion<string>();
        builder.Property(reminder => reminder.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(reminder => reminder.CreatedAt).HasColumnName("created_at");
        builder.Property(reminder => reminder.UpdatedAt).HasColumnName("updated_at");
        builder.Property(reminder => reminder.Version).HasColumnName("version").IsConcurrencyToken();

        builder.HasOne<Team>().WithMany().HasForeignKey(reminder => reminder.TeamId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(reminder => reminder.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(reminder => new { reminder.NextOccurrenceAt, reminder.Id })
            .HasDatabaseName("ix_reminders_due").HasFilter("status = 'Active'");
    }
}

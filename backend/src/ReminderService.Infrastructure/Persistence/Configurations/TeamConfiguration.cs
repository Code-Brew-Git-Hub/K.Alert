using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Configurations;

internal sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        builder.ToTable("teams");
        builder.HasKey(team => team.Id);
        builder.Property(team => team.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(team => team.Name).HasColumnName("name").IsRequired();
        builder.Property(team => team.CreatedAt).HasColumnName("created_at");
    }
}

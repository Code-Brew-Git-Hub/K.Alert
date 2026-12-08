using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Configurations;

internal sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>
{
    public void Configure(EntityTypeBuilder<TeamMember> builder)
    {
        builder.ToTable("team_members", table => table.HasCheckConstraint(
            "ck_team_members_role", "role IN ('Owner', 'Member')"));
        builder.HasKey(member => new { member.TeamId, member.UserId });
        builder.Property(member => member.TeamId).HasColumnName("team_id");
        builder.Property(member => member.UserId).HasColumnName("user_id");
        builder.Property(member => member.Role).HasColumnName("role").HasConversion<string>();
        builder.Property(member => member.JoinedAt).HasColumnName("joined_at");

        builder.HasOne<Team>().WithMany().HasForeignKey(member => member.TeamId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(member => member.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

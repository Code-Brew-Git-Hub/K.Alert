using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Configurations;

internal sealed class TeamInvitationConfiguration : IEntityTypeConfiguration<TeamInvitation>
{
    public void Configure(EntityTypeBuilder<TeamInvitation> builder)
    {
        builder.ToTable("team_invitations", table =>
        {
            table.HasCheckConstraint(
                "ck_team_invitations_acceptance_pair", "(accepted_at IS NULL) = (accepted_by_user_id IS NULL)");
            table.HasCheckConstraint(
                "ck_team_invitations_acceptance_or_revocation", "accepted_at IS NULL OR revoked_at IS NULL");
        });
        builder.HasKey(invitation => invitation.Id);
        builder.Property(invitation => invitation.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(invitation => invitation.TeamId).HasColumnName("team_id");
        builder.Property(invitation => invitation.TokenHash).HasColumnName("token_hash").IsRequired();
        builder.Property(invitation => invitation.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(invitation => invitation.CreatedAt).HasColumnName("created_at");
        builder.Property(invitation => invitation.ExpiresAt).HasColumnName("expires_at");
        builder.Property(invitation => invitation.AcceptedByUserId).HasColumnName("accepted_by_user_id");
        builder.Property(invitation => invitation.AcceptedAt).HasColumnName("accepted_at");
        builder.Property(invitation => invitation.RevokedAt).HasColumnName("revoked_at");

        builder.HasOne<Team>().WithMany().HasForeignKey(invitation => invitation.TeamId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(invitation => invitation.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(invitation => invitation.AcceptedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(invitation => invitation.TokenHash).HasDatabaseName("ux_team_invitations_token_hash")
            .IsUnique();
    }
}

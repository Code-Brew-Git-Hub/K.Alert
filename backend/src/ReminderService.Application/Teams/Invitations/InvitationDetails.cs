using ReminderService.Domain.Entities;

namespace ReminderService.Application.Teams.Invitations;

public sealed record InvitationDetails(
    Guid Id,
    Guid CreatedByUserId,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    Guid? AcceptedByUserId,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? RevokedAt,
    InvitationStatus Status)
{
    public static InvitationDetails From(TeamInvitation invitation, DateTimeOffset now)
    {
        return new InvitationDetails(invitation.Id, invitation.CreatedByUserId, invitation.CreatedAt,
            invitation.ExpiresAt, invitation.AcceptedByUserId, invitation.AcceptedAt, invitation.RevokedAt,
            GetStatus(invitation, now));
    }

    internal static InvitationStatus GetStatus(TeamInvitation invitation, DateTimeOffset now)
    {
        if (invitation.AcceptedAt.HasValue)
            return InvitationStatus.Accepted;
        if (invitation.RevokedAt.HasValue)
            return InvitationStatus.Revoked;
        return now >= invitation.ExpiresAt ? InvitationStatus.Expired : InvitationStatus.Active;
    }
}

namespace ReminderService.Application.Teams.Invitations;

public sealed record CreatedInvitation(
    Guid Id,
    string InviteUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    InvitationStatus Status);

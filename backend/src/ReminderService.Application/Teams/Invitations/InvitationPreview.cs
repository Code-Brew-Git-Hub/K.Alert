namespace ReminderService.Application.Teams.Invitations;

public sealed record InvitationPreview(string TeamName, DateTimeOffset ExpiresAt, InvitationStatus Status);

using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public sealed record InvitationWithTeam(TeamInvitation Invitation, Team Team);

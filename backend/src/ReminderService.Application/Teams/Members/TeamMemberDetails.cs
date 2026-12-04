using ReminderService.Domain.Enums;

namespace ReminderService.Application.Teams.Members;

public sealed record TeamMemberDetails(Guid UserId, string DisplayName, TeamRole Role, DateTimeOffset JoinedAt);

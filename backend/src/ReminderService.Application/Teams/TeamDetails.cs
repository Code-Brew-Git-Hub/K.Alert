using ReminderService.Domain.Enums;

namespace ReminderService.Application.Teams;

public sealed record TeamDetails(Guid Id, string Name, DateTimeOffset CreatedAt, TeamRole CurrentUserRole);

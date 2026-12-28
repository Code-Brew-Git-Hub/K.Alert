using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Domain.Entities;

public class TeamMember
{
    public TeamMember(
        Guid teamId,
        Guid userId,
        TeamRole role,
        DateTimeOffset joinedAt)
    {
        ValidateTeamId(teamId);
        ValidateUserId(userId);
        ValidateRole(role);

        TeamId = teamId;
        UserId = userId;
        Role = role;
        JoinedAt = joinedAt;
    }

    public Guid TeamId { get; private set; }
    public Guid UserId { get; private set; }
    public TeamRole Role { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }

    public void ChangeRole(TeamRole role)
    {
        ValidateRole(role);

        Role = role;
    }

    private static void ValidateRole(TeamRole role)
    {
        if (!Enum.IsDefined(role))
            throw new DomainValidationException(
                DomainValidationError.InvalidRole,
                "Указана неизвестная роль участника команды.");
    }

    private static void ValidateTeamId(Guid teamId)
    {
        if (teamId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор команды не должен быть пустым.",
                nameof(teamId));
    }

    private static void ValidateUserId(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException(
                "Идентификатор пользователя не должен быть пустым.",
                nameof(userId));
    }
}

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
        DomainValidator.ValidateId(teamId, "Идентификатор команды");
        DomainValidator.ValidateId(userId, "Идентификатор пользователя");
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
}

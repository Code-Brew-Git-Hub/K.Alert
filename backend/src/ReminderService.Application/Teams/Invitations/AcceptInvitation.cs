using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Application.Errors;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Teams.Invitations;

public sealed class AcceptInvitation(
    IInvitationRepository invitations,
    ITeamRepository teams,
    ITeamMemberRepository members,
    ISecretTokenService tokens,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task<TeamDetails> ExecuteAsync(string secret, Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        SecretTokenFormat.Validate(secret);
        if (currentUserId == Guid.Empty)
            throw new ArgumentException("Требуется идентификатор текущего пользователя.", nameof(currentUserId));
        cancellationToken.ThrowIfCancellationRequested();
        var hash = tokens.HashToken(secret);
        return transactions.RunAsync(async token =>
        {
            var found = await invitations.FindByTokenHashAsync(hash, token)
                        ?? throw new ApplicationErrorException(ApplicationError.InvitationNotFound,
                            "Приглашение не найдено.");
            if (!await teams.LockAsync(found.Team.Id, token))
                throw new ApplicationErrorException(ApplicationError.InvitationNotFound, "Приглашение не найдено.");
            var entry = await invitations.GetForTeamUpdateAsync(found.Team.Id, found.Invitation.Id, token)
                        ?? throw new ApplicationErrorException(ApplicationError.InvitationNotFound,
                            "Приглашение не найдено.");
            var member = await members.GetAsync(entry.Team.Id, currentUserId, token);
            var invitation = entry.Invitation;
            if (invitation.AcceptedByUserId == currentUserId && invitation.AcceptedAt.HasValue && member is not null)
                return new TeamDetails(entry.Team.Id, entry.Team.Name, entry.Team.CreatedAt, member.Role);

            var now = timeProvider.GetUtcNow();
            invitation.Accept(currentUserId, now);
            if (member is not null)
                throw new ApplicationErrorException(ApplicationError.AlreadyTeamMember,
                    "Пользователь уже состоит в команде.");
            await members.AddAsync(new TeamMember(entry.Team.Id, currentUserId, TeamRole.Member, now), token);
            return new TeamDetails(entry.Team.Id, entry.Team.Name, entry.Team.CreatedAt, TeamRole.Member);
        }, cancellationToken);
    }
}

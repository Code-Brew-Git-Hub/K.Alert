using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;

namespace ReminderService.Application.Teams.Invitations;

public sealed class RevokeInvitation(
    IInvitationRepository invitations,
    TeamAccessService teamAccess,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task ExecuteAsync(Guid teamId, Guid invitationId, Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (invitationId == Guid.Empty)
            throw new ApplicationValidationException("invitationId", "Укажите идентификатор приглашения.");
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireOwnerAsync(teamId, currentUserId, token);
            var entry = await invitations.GetForTeamUpdateAsync(teamId, invitationId, token)
                        ?? throw new ApplicationErrorException(ApplicationError.InvitationNotFound,
                            "Приглашение не найдено.");
            token.ThrowIfCancellationRequested();
            entry.Invitation.Revoke(timeProvider.GetUtcNow());
            return true;
        }, cancellationToken);
    }
}

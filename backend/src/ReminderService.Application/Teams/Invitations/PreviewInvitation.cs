using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Application.Errors;

namespace ReminderService.Application.Teams.Invitations;

public sealed class PreviewInvitation(
    IInvitationRepository invitations,
    ISecretTokenService tokens,
    TimeProvider timeProvider)
{
    public async Task<InvitationPreview> ExecuteAsync(string secret, CancellationToken cancellationToken = default)
    {
        SecretTokenFormat.Validate(secret);
        cancellationToken.ThrowIfCancellationRequested();
        var entry = await invitations.FindByTokenHashAsync(tokens.HashToken(secret), cancellationToken)
                    ?? throw new ApplicationErrorException(ApplicationError.InvitationNotFound,
                        "Приглашение не найдено.");
        return new InvitationPreview(entry.Team.Name, entry.Invitation.ExpiresAt,
            InvitationDetails.GetStatus(entry.Invitation, timeProvider.GetUtcNow()));
    }
}

using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Domain.Entities;

namespace ReminderService.Application.Teams.Invitations;

public sealed class CreateInvitation(
    IInvitationRepository invitations,
    ISecretTokenService tokens,
    TeamAccessService teamAccess,
    ITransactionRunner transactions,
    TimeProvider timeProvider,
    InvitationLinkOptions links)
{
    public Task<CreatedInvitation> ExecuteAsync(Guid teamId, Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            await teamAccess.RequireOwnerAsync(teamId, currentUserId, token);
            var secret = tokens.GenerateToken();
            SecretTokenFormat.Validate(secret);
            var now = timeProvider.GetUtcNow();
            var invitation = new TeamInvitation(Guid.NewGuid(), teamId, tokens.HashToken(secret), currentUserId, now);
            await invitations.AddAsync(invitation, token);
            var url = new Uri(links.ApplicationBaseUri, "invitations/" + secret).AbsoluteUri;
            return new CreatedInvitation(invitation.Id, url, now, invitation.ExpiresAt, InvitationStatus.Active);
        }, cancellationToken);
    }
}

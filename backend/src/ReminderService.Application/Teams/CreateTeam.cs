using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Application.Teams;

public sealed class CreateTeam(
    ITeamRepository teams,
    ITeamMemberRepository members,
    ITransactionRunner transactions,
    TimeProvider timeProvider)
{
    public Task<TeamDetails> ExecuteAsync(
        CreateTeamCommand command,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (currentUserId == Guid.Empty)
            throw new ArgumentException("Требуется идентификатор текущего пользователя.", nameof(currentUserId));
        cancellationToken.ThrowIfCancellationRequested();
        return transactions.RunAsync(async token =>
        {
            token.ThrowIfCancellationRequested();
            var now = timeProvider.GetUtcNow();
            Team team;
            try
            {
                team = new Team(Guid.NewGuid(), command.Name, now);
            }
            catch (DomainValidationException exception)
            {
                throw ApplicationValidationException.FromDomain(exception);
            }

            var owner = new TeamMember(team.Id, currentUserId, TeamRole.Owner, now);
            await teams.AddAsync(team, token);
            await members.AddAsync(owner, token);
            return new TeamDetails(team.Id, team.Name, team.CreatedAt, owner.Role);
        }, cancellationToken);
    }
}

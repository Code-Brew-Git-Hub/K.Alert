using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;
using ReminderService.Application.Teams.Invitations;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.UnitTests.ApplicationTests.InvitationTests;

public class InvitationScenariosTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private static readonly string Secret = new('A', 43);
    private readonly Guid ownerId = Guid.NewGuid();
    private readonly Guid userId = Guid.NewGuid();
    private AcceptInvitation accept = null!;
    private Clock clock = null!;
    private CreateInvitation create = null!;
    private ListInvitations list = null!;
    private PreviewInvitation preview = null!;
    private RevokeInvitation revoke = null!;
    private Storage storage = null!;
    private Tokens tokens = null!;

    [SetUp]
    public void SetUp()
    {
        storage = new Storage();
        storage.Members.Add(new TeamMember(storage.Team.Id, ownerId, TeamRole.Owner, Now.AddDays(-30)));
        tokens = new Tokens();
        clock = new Clock();
        var access = new TeamAccessService(storage, storage);
        create = new CreateInvitation(storage, tokens, access, storage, clock,
            new InvitationLinkOptions(new Uri("https://example.com/app/")));
        list = new ListInvitations(storage, access, storage, clock);
        preview = new PreviewInvitation(storage, tokens, clock);
        revoke = new RevokeInvitation(storage, access, storage, clock);
        accept = new AcceptInvitation(storage, storage, storage, tokens, storage, clock);
    }

    [Test]
    public async Task Create_ReturnsLinkAndStoresOnlyHashWithSevenDayExpiration()
    {
        var result = await create.ExecuteAsync(storage.Team.Id, ownerId);
        var invitation = storage.Invitations.Single();
        Assert.That(result.InviteUrl, Is.EqualTo("https://example.com/app/invitations/" + Secret));
        Assert.That(result.Id, Is.EqualTo(invitation.Id));
        Assert.That(invitation.TokenHash, Is.EqualTo(tokens.HashToken(Secret)));
        Assert.That(invitation.TokenHash, Is.Not.EqualTo(Secret));
        Assert.That(invitation.CreatedByUserId, Is.EqualTo(ownerId));
        Assert.That(invitation.CreatedAt, Is.EqualTo(Now));
        Assert.That(result.ExpiresAt, Is.EqualTo(Now.AddDays(7)));
        Assert.That(result.Status, Is.EqualTo(InvitationStatus.Active));
    }

    [Test]
    public async Task List_ReportsComputedStatusesAndDoesNotExposeSecrets()
    {
        var active = Seed();
        var accepted = Seed(token: new string('Q', 43));
        accepted.Accept(userId, Now);
        var revoked = Seed(token: new string('g', 43));
        revoked.Revoke(Now);
        var expired = Seed(Now.AddDays(-8), new string('w', 43));
        var result = await list.ExecuteAsync(storage.Team.Id, ownerId);
        Assert.That(result.Single(x => x.Id == active.Id).Status, Is.EqualTo(InvitationStatus.Active));
        Assert.That(result.Single(x => x.Id == accepted.Id).Status, Is.EqualTo(InvitationStatus.Accepted));
        Assert.That(result.Single(x => x.Id == revoked.Id).Status, Is.EqualTo(InvitationStatus.Revoked));
        Assert.That(result.Single(x => x.Id == expired.Id).Status, Is.EqualTo(InvitationStatus.Expired));
        Assert.That(result.Last().Id, Is.EqualTo(expired.Id));
        var json = JsonSerializer.Serialize(result);
        Assert.That(json, Does.Not.Contain(Secret));
        Assert.That(json, Does.Not.Contain(active.TokenHash));
    }

    [TestCase(InvitationStatus.Active)]
    [TestCase(InvitationStatus.Accepted)]
    [TestCase(InvitationStatus.Revoked)]
    [TestCase(InvitationStatus.Expired)]
    public async Task Preview_PublicRead_ReturnsLimitedInfoWithoutUsingInvitation(InvitationStatus status)
    {
        var invitation = Seed();
        switch (status)
        {
            case InvitationStatus.Accepted:
                invitation.Accept(userId, Now);
                clock.Now = Now.AddDays(8);
                break;
            case InvitationStatus.Revoked:
                invitation.Revoke(Now);
                break;
            case InvitationStatus.Expired:
                clock.Now = invitation.ExpiresAt;
                break;
        }

        var result = await preview.ExecuteAsync(Secret);
        Assert.That(result.TeamName, Is.EqualTo(storage.Team.Name));
        Assert.That(result.ExpiresAt, Is.EqualTo(invitation.ExpiresAt));
        Assert.That(result.Status, Is.EqualTo(status));
        Assert.That(storage.Members, Has.Count.EqualTo(1));
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [Test]
    public async Task Accept_ActiveInvitation_CreatesMemberAndAcceptanceTogether()
    {
        var invitation = Seed();
        var result = await accept.ExecuteAsync(Secret, userId);
        Assert.That(result.Id, Is.EqualTo(storage.Team.Id));
        Assert.That(result.CurrentUserRole, Is.EqualTo(TeamRole.Member));
        Assert.That(storage.Members.Single(x => x.UserId == userId).Role, Is.EqualTo(TeamRole.Member));
        Assert.That(storage.Members.Single(x => x.UserId == userId).JoinedAt, Is.EqualTo(Now));
        Assert.That(storage.Invitations.Single(x => x.Id == invitation.Id).AcceptedByUserId, Is.EqualTo(userId));
        Assert.That(storage.Invitations.Single().AcceptedAt, Is.EqualTo(Now));
    }

    [Test]
    public async Task Accept_RepeatedBySameMember_ReturnsCurrentRoleEvenAfterExpiration()
    {
        Seed();
        await accept.ExecuteAsync(Secret, userId);
        storage.Members.Single(x => x.UserId == userId).ChangeRole(TeamRole.Owner);
        clock.Now = Now.AddDays(8);
        var result = await accept.ExecuteAsync(Secret, userId);
        Assert.That(result.CurrentUserRole, Is.EqualTo(TeamRole.Owner));
        Assert.That(storage.Members, Has.Count.EqualTo(2));
        Assert.That(storage.Invitations.Single().AcceptedAt, Is.EqualTo(Now));
    }

    [Test]
    public async Task Accept_AfterLeaving_CannotRejoinWithUsedLink()
    {
        Seed();
        await accept.ExecuteAsync(Secret, userId);
        storage.Members.RemoveAll(x => x.UserId == userId);
        AssertDomainError(() => accept.ExecuteAsync(Secret, userId), DomainError.InvitationAlreadyAccepted);
        Assert.That(storage.Members.Any(x => x.UserId == userId), Is.False);
    }

    [Test]
    public async Task Accept_ByAnotherUserAfterAcceptance_IsRejected()
    {
        Seed();
        await accept.ExecuteAsync(Secret, userId);
        AssertDomainError(() => accept.ExecuteAsync(Secret, Guid.NewGuid()), DomainError.InvitationAlreadyAccepted);
        Assert.That(storage.Members, Has.Count.EqualTo(2));
    }

    [Test]
    public void Accept_ExistingMember_DoesNotUseActiveInvitation()
    {
        Seed();
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => accept.ExecuteAsync(Secret, ownerId));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.AlreadyTeamMember));
        Assert.That(storage.Invitations.Single().AcceptedAt, Is.Null);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Accept_ExpiredOrRevoked_IsRejected(bool expired)
    {
        var invitation = Seed();
        if (expired)
            clock.Now = invitation.ExpiresAt;
        else
            invitation.Revoke(Now);
        AssertDomainError(() => accept.ExecuteAsync(Secret, userId),
            expired ? DomainError.InvitationExpired : DomainError.InvitationRevoked);
        Assert.That(storage.Members, Has.Count.EqualTo(1));
    }

    [Test]
    public void Accept_RechecksInvitationAfterTeamLock()
    {
        Seed();
        storage.OnTeamLock = () => storage.WorkingInvitations!.Single().Revoke(Now);
        AssertDomainError(() => accept.ExecuteAsync(Secret, userId), DomainError.InvitationRevoked);
    }

    [Test]
    public async Task Revoke_ActiveAndRepeatedRequest_PreservesFirstTimestamp()
    {
        var invitation = Seed();
        await revoke.ExecuteAsync(storage.Team.Id, invitation.Id, ownerId);
        clock.Now = Now.AddDays(1);
        await revoke.ExecuteAsync(storage.Team.Id, invitation.Id, ownerId);
        Assert.That(storage.Invitations.Single().RevokedAt, Is.EqualTo(Now));
    }

    [Test]
    public async Task Revoke_Expired_IsSuccessfulWithoutChanges()
    {
        var invitation = Seed(Now.AddDays(-8));
        await revoke.ExecuteAsync(storage.Team.Id, invitation.Id, ownerId);
        Assert.That(storage.Invitations.Single().RevokedAt, Is.Null);
    }

    [Test]
    public async Task Revoke_AcceptedInvitation_IsRejectedAndMembershipRemains()
    {
        var invitation = Seed();
        await accept.ExecuteAsync(Secret, userId);
        AssertDomainError(() => revoke.ExecuteAsync(storage.Team.Id, invitation.Id, ownerId),
            DomainError.InvitationAlreadyAccepted);
        Assert.That(storage.Members.Any(x => x.UserId == userId), Is.True);
    }

    [TestCase("create")]
    [TestCase("list")]
    [TestCase("revoke")]
    public void OwnerActions_AreForbiddenForMember(string action)
    {
        var invitation = Seed();
        storage.Members.Single().ChangeRole(TeamRole.Member);
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => InvokeOwner(action, invitation.Id));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.Forbidden));
    }

    [TestCase("create")]
    [TestCase("list")]
    [TestCase("revoke")]
    public void OwnerActions_RejectNonMember(string action)
    {
        var invitation = Seed();
        storage.Members.Clear();
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => InvokeOwner(action, invitation.Id));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.TeamNotFound));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("short")]
    [TestCase("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    [TestCase("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA@A")]
    [TestCase(" AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void InvalidToken_IsRejectedForPreviewAndAccept(string? secret)
    {
        var first = Assert.ThrowsAsync<ApplicationValidationException>(() => preview.ExecuteAsync(secret!));
        var second = Assert.Throws<ApplicationValidationException>(() => accept.ExecuteAsync(secret!, userId));
        Assert.That(first!.Errors.ContainsKey("token"), Is.True);
        Assert.That(second!.Errors.ContainsKey("token"), Is.True);
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [Test]
    public void UnknownToken_IsNotFound()
    {
        Seed();
        var unknown = new string('Q', 43);
        var first = Assert.ThrowsAsync<ApplicationErrorException>(() => preview.ExecuteAsync(unknown));
        var second = Assert.ThrowsAsync<ApplicationErrorException>(() => accept.ExecuteAsync(unknown, userId));
        Assert.That(first!.Error, Is.EqualTo(ApplicationError.InvitationNotFound));
        Assert.That(second!.Error, Is.EqualTo(ApplicationError.InvitationNotFound));
    }

    [Test]
    public void Revoke_InvitationFromOtherTeam_IsNotFound()
    {
        var invitation = new TeamInvitation(Guid.NewGuid(), Guid.NewGuid(), tokens.HashToken(Secret), ownerId, Now);
        storage.Invitations.Add(invitation);
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() =>
            revoke.ExecuteAsync(storage.Team.Id, invitation.Id, ownerId));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.InvitationNotFound));
    }

    [TestCase("create")]
    [TestCase("accept")]
    [TestCase("revoke")]
    public void CommitFailure_DoesNotPersistChanges(string action)
    {
        var invitation = action == "create" ? null : Seed();
        storage.CommitFailure = new InvalidOperationException("Commit failed");
        var error = Assert.ThrowsAsync<InvalidOperationException>(() => action == "accept"
            ? accept.ExecuteAsync(Secret, userId)
            : InvokeOwner(action, invitation?.Id ?? Guid.NewGuid()));
        Assert.That(error, Is.SameAs(storage.CommitFailure));
        Assert.That(storage.Invitations.Count, Is.EqualTo(action == "create" ? 0 : 1));
        Assert.That(storage.Members, Has.Count.EqualTo(1));
        Assert.That(storage.Invitations.All(x => x.AcceptedAt is null && x.RevokedAt is null), Is.True);
    }

    [Test]
    public void Accept_MembershipWriteFailure_DoesNotUseInvitation()
    {
        Seed();
        storage.FailMemberAdd = true;
        Assert.ThrowsAsync<InvalidOperationException>(() => accept.ExecuteAsync(Secret, userId));
        Assert.That(storage.Invitations.Single().AcceptedAt, Is.Null);
        Assert.That(storage.Members, Has.Count.EqualTo(1));
    }

    [TestCase("create")]
    [TestCase("list")]
    [TestCase("revoke")]
    [TestCase("accept")]
    [TestCase("preview")]
    public void Cancellation_DoesNotOpenTransaction(string action)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            if (action == "accept")
                await accept.ExecuteAsync(Secret, userId, cancellation.Token);
            else if (action == "preview")
                await preview.ExecuteAsync(Secret, cancellation.Token);
            else
                await InvokeOwner(action, Guid.NewGuid(), cancellation.Token);
        });
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    private Task InvokeOwner(string action, Guid invitationId, CancellationToken token = default)
    {
        return action switch
        {
            "create" => create.ExecuteAsync(storage.Team.Id, ownerId, token),
            "list" => list.ExecuteAsync(storage.Team.Id, ownerId, token),
            "revoke" => revoke.ExecuteAsync(storage.Team.Id, invitationId, ownerId, token),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
    }

    private static void AssertDomainError(Func<Task> action, DomainError expected)
    {
        var error = Assert.ThrowsAsync<DomainRuleException>(async () => await action());
        Assert.That(error!.Error, Is.EqualTo(expected));
    }

    private TeamInvitation Seed(DateTimeOffset? createdAt = null, string? token = null)
    {
        var invitation = new TeamInvitation(Guid.NewGuid(), storage.Team.Id, tokens.HashToken(token ?? Secret), ownerId,
            createdAt ?? Now);
        storage.Invitations.Add(invitation);
        return invitation;
    }

    private sealed class Tokens : ISecretTokenService
    {
        public string GenerateToken()
        {
            return Secret;
        }

        public string HashToken(string token)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        }
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = InvitationScenariosTests.Now;

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    private sealed class Storage : IInvitationRepository, ITeamRepository, ITeamMemberRepository, ITransactionRunner
    {
        private bool teamLocked;
        private List<TeamMember>? workingMembers;
        public Team Team { get; } = new(Guid.NewGuid(), "Команда", Now.AddDays(-30));
        public List<TeamInvitation> Invitations { get; private set; } = [];
        public List<TeamMember> Members { get; private set; } = [];
        public int TransactionCount { get; private set; }
        public Exception? CommitFailure { get; set; }
        public bool FailMemberAdd { get; set; }
        public Action? OnTeamLock { get; set; }
        public List<TeamInvitation>? WorkingInvitations { get; private set; }

        public Task AddAsync(TeamInvitation invitation, CancellationToken cancellationToken)
        {
            Assert.That(teamLocked, Is.True);
            WorkingInvitations!.Add(invitation);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<TeamInvitation>> ListForTeamAsync(Guid teamId, CancellationToken cancellationToken)
        {
            Assert.That(teamLocked, Is.True);
            IReadOnlyList<TeamInvitation> result = WorkingInvitations!.Where(x => x.TeamId == teamId).Select(Copy)
                .ToArray();
            return Task.FromResult(result);
        }

        public Task<InvitationWithTeam?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken)
        {
            var found = (WorkingInvitations ?? Invitations).SingleOrDefault(x =>
                x.TokenHash == tokenHash && x.TeamId == Team.Id);
            return Task.FromResult(found is null ? null : new InvitationWithTeam(Copy(found), Team));
        }

        public Task<InvitationWithTeam?> GetForTeamUpdateAsync(Guid teamId, Guid invitationId,
            CancellationToken cancellationToken)
        {
            Assert.That(teamLocked, Is.True);
            var found = WorkingInvitations!.SingleOrDefault(x => x.Id == invitationId && x.TeamId == teamId);
            return Task.FromResult(found is null ? null : new InvitationWithTeam(found, Team));
        }

        public Task<TeamMember?> GetAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
        {
            Assert.That(teamLocked, Is.True);
            return Task.FromResult(workingMembers!.SingleOrDefault(x => x.TeamId == teamId && x.UserId == userId));
        }

        public async Task<bool> IsMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
        {
            return await GetAsync(teamId, userId, cancellationToken) is not null;
        }

        public Task AddAsync(TeamMember entity, CancellationToken cancellationToken)
        {
            Assert.That(teamLocked, Is.True);
            if (FailMemberAdd)
                throw new InvalidOperationException("Membership failed");
            workingMembers!.Add(entity);
            return Task.CompletedTask;
        }

        public Task<int> CountOwnersAsync(Guid teamId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task RemoveAsync(TeamMember member, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<bool> LockAsync(Guid id, CancellationToken cancellationToken)
        {
            Assert.That(WorkingInvitations, Is.Not.Null);
            OnTeamLock?.Invoke();
            teamLocked = id == Team.Id;
            return Task.FromResult(teamLocked);
        }

        public Task AddAsync(Team entity, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
        {
            Assert.That(WorkingInvitations, Is.Null);
            TransactionCount++;
            WorkingInvitations = Invitations.Select(Copy).ToList();
            workingMembers = Members.Select(x => new TeamMember(x.TeamId, x.UserId, x.Role, x.JoinedAt)).ToList();
            try
            {
                var result = await action(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (CommitFailure is not null)
                    throw CommitFailure;
                Invitations = WorkingInvitations;
                Members = workingMembers;
                return result;
            }
            finally
            {
                WorkingInvitations = null;
                workingMembers = null;
                teamLocked = false;
            }
        }

        private static TeamInvitation Copy(TeamInvitation source)
        {
            var copy = new TeamInvitation(source.Id, source.TeamId, source.TokenHash, source.CreatedByUserId,
                source.CreatedAt);
            foreach (var property in typeof(TeamInvitation).GetProperties().Where(x => x.CanWrite))
                property.SetValue(copy, property.GetValue(source));
            return copy;
        }
    }
}

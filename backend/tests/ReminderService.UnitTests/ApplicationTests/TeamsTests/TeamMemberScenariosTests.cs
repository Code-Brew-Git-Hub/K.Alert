using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;
using ReminderService.Application.Teams.Members;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.UnitTests.ApplicationTests.TeamsTests;

public class TeamMemberScenariosTests
{
    private static readonly DateTimeOffset JoinedAt = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private readonly Guid memberId = Guid.NewGuid();
    private readonly Guid ownerId = Guid.NewGuid();
    private readonly Guid teamId = Guid.NewGuid();
    private ChangeMemberRole change = null!;
    private LeaveTeam leave = null!;
    private ListTeamMembers list = null!;
    private RemoveTeamMember remove = null!;
    private Storage storage = null!;

    [SetUp]
    public void SetUp()
    {
        storage = new Storage();
        Seed(ownerId, TeamRole.Owner);
        Seed(memberId, TeamRole.Member);
        var access = new TeamAccessService(storage, storage);
        list = new ListTeamMembers(storage, access, storage);
        change = new ChangeMemberRole(storage, storage, access, storage);
        remove = new RemoveTeamMember(storage, access, storage);
        leave = new LeaveTeam(storage, access, storage);
    }

    [TestCase(TeamRole.Owner)]
    [TestCase(TeamRole.Member)]
    public async Task List_AnyMemberSeesOnlyCurrentTeamInOrder(TeamRole callerRole)
    {
        var actor = callerRole == TeamRole.Owner ? ownerId : memberId;
        Seed(Guid.NewGuid(), TeamRole.Owner, true);
        var early = Seed(Guid.NewGuid(), TeamRole.Member, joinedAt: JoinedAt.AddDays(-1));
        var result = await list.ExecuteAsync(teamId, actor);
        var expected = storage.Members.Where(x => x.TeamId == teamId)
            .OrderBy(x => x.JoinedAt).ThenBy(x => x.UserId).Select(x => x.UserId);
        Assert.That(result.Select(x => x.UserId), Is.EqualTo(expected));
        Assert.That(result.First().UserId, Is.EqualTo(early.UserId));
        Assert.That(result.Single(x => x.UserId == ownerId).DisplayName, Is.EqualTo("Участник"));
        Assert.That(result.Single(x => x.UserId == ownerId).Role, Is.EqualTo(TeamRole.Owner));
    }

    [Test]
    public async Task Change_PromotesMemberAndReturnsCurrentDisplayName()
    {
        storage.Names[memberId] = "Новое имя";
        var result = await change.ExecuteAsync(new ChangeMemberRoleCommand(teamId, memberId, TeamRole.Owner), ownerId);
        Assert.That(result.UserId, Is.EqualTo(memberId));
        Assert.That(result.DisplayName, Is.EqualTo("Новое имя"));
        Assert.That(result.Role, Is.EqualTo(TeamRole.Owner));
        Assert.That(result.JoinedAt, Is.EqualTo(JoinedAt));
        Assert.That(storage.Members.Single(x => x.UserId == memberId).Role, Is.EqualTo(TeamRole.Owner));
    }

    [Test]
    public async Task Change_SameRole_IsSuccessfulWithoutOwnerCountCheck()
    {
        var result = await change.ExecuteAsync(new ChangeMemberRoleCommand(teamId, ownerId, TeamRole.Owner), ownerId);
        Assert.That(result.Role, Is.EqualTo(TeamRole.Owner));
        Assert.That(storage.OwnerCountReads, Is.Zero);
    }

    [Test]
    public void Change_LastOwnerCannotDemoteSelf()
    {
        AssertError(() => change.ExecuteAsync(new ChangeMemberRoleCommand(teamId, ownerId, TeamRole.Member), ownerId),
            ApplicationError.LastOwner);
        Assert.That(storage.Members.Single(x => x.UserId == ownerId).Role, Is.EqualTo(TeamRole.Owner));
    }

    [Test]
    public async Task Change_OwnerCanDemoteSelfWhenAnotherOwnerRemains()
    {
        Seed(Guid.NewGuid(), TeamRole.Owner);
        var result = await change.ExecuteAsync(new ChangeMemberRoleCommand(teamId, ownerId, TeamRole.Member), ownerId);
        Assert.That(result.Role, Is.EqualTo(TeamRole.Member));
        Assert.That(storage.Members.Count(x => x.Role == TeamRole.Owner), Is.EqualTo(1));
        AssertError(() => remove.ExecuteAsync(teamId, memberId, ownerId), ApplicationError.Forbidden);
    }

    [Test]
    public async Task Changes_AreRecheckedAgainstPreviouslyCommittedMembership()
    {
        var another = Seed(Guid.NewGuid(), TeamRole.Owner);
        await change.ExecuteAsync(new ChangeMemberRoleCommand(teamId, ownerId, TeamRole.Member), ownerId);
        AssertError(() => leave.ExecuteAsync(teamId, another.UserId), ApplicationError.LastOwner);
        Assert.That(storage.Members.Count(x => x.Role == TeamRole.Owner), Is.EqualTo(1));
    }

    [TestCase(TeamRole.Member)]
    [TestCase(TeamRole.Owner)]
    public async Task Remove_OtherParticipant_IsRemoved(TeamRole role)
    {
        storage.Members.Single(x => x.UserId == memberId).ChangeRole(role);
        await remove.ExecuteAsync(teamId, memberId, ownerId);
        Assert.That(storage.Members.Select(x => x.UserId), Is.EqualTo(new[] { ownerId }));
        AssertError(() => remove.ExecuteAsync(teamId, memberId, ownerId), ApplicationError.TeamMemberNotFound);
    }

    [Test]
    public void Remove_Self_RequiresLeaveEndpoint()
    {
        AssertError(() => remove.ExecuteAsync(teamId, ownerId, ownerId), ApplicationError.UseLeaveEndpoint);
        Assert.That(storage.Members, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task Leave_MemberCanExitAndRepeatedExitIsNotFound()
    {
        await leave.ExecuteAsync(teamId, memberId);
        Assert.That(storage.Members.Any(x => x.UserId == memberId), Is.False);
        Assert.That(storage.OwnerCountReads, Is.Zero);
        AssertError(() => leave.ExecuteAsync(teamId, memberId), ApplicationError.TeamNotFound);
    }

    [Test]
    public void Leave_LastOwnerIsProtected()
    {
        AssertError(() => leave.ExecuteAsync(teamId, ownerId), ApplicationError.LastOwner);
        Assert.That(storage.Members, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task Leave_OwnerCanExitWhenAnotherOwnerRemains()
    {
        var another = Seed(Guid.NewGuid(), TeamRole.Owner);
        await leave.ExecuteAsync(teamId, ownerId);
        Assert.That(storage.Members.Any(x => x.UserId == ownerId), Is.False);
        Assert.That(storage.Members.Single(x => x.UserId == another.UserId).Role, Is.EqualTo(TeamRole.Owner));
    }

    [TestCase("change")]
    [TestCase("remove")]
    public void MemberCannotManageOtherParticipants(string action)
    {
        AssertError(() => Invoke(action, memberId), ApplicationError.Forbidden);
        Assert.That(storage.OwnerCountReads, Is.Zero);
    }

    [TestCase("list")]
    [TestCase("change")]
    [TestCase("remove")]
    [TestCase("leave")]
    public void NonMemberCannotAccessTeam(string action)
    {
        AssertError(() => Invoke(action, Guid.NewGuid()), ApplicationError.TeamNotFound);
        Assert.That(storage.OwnerCountReads, Is.Zero);
    }

    [TestCase("change")]
    [TestCase("remove")]
    public void TargetFromAnotherTeamIsNotFound(string action)
    {
        var target = Seed(Guid.NewGuid(), TeamRole.Member, true);
        AssertError(() => Invoke(action, target: target.UserId), ApplicationError.TeamMemberNotFound);
    }

    [TestCase("list")]
    [TestCase("change")]
    [TestCase("remove")]
    [TestCase("leave")]
    public void MissingTeamIsNotFound(string action)
    {
        storage.TeamExists = false;
        AssertError(() => Invoke(action), ApplicationError.TeamNotFound);
    }

    [Test]
    public void InvalidRoleIsRejectedBeforeTransaction()
    {
        var error = Assert.Throws<ApplicationValidationException>(() =>
            change.ExecuteAsync(new ChangeMemberRoleCommand(teamId, memberId, (TeamRole)999), ownerId));
        Assert.That(error!.Errors.ContainsKey("role"), Is.True);
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [TestCase("change")]
    [TestCase("remove")]
    public void EmptyTargetIsRejected(string action)
    {
        var error = Assert.Throws<ApplicationValidationException>(() => { _ = Invoke(action, target: Guid.Empty); });
        Assert.That(error!.Errors.ContainsKey("userId"), Is.True);
    }

    [TestCase("change")]
    [TestCase("remove")]
    [TestCase("leave")]
    public void CommitFailurePreservesMemberships(string action)
    {
        storage.CommitFailure = new InvalidOperationException("Commit failed");
        var actor = action == "leave" ? memberId : ownerId;
        var error = Assert.ThrowsAsync<InvalidOperationException>(() => Invoke(action, actor));
        Assert.That(error, Is.SameAs(storage.CommitFailure));
        Assert.That(storage.Members, Has.Count.EqualTo(2));
        Assert.That(storage.Members.Single(x => x.UserId == memberId).Role, Is.EqualTo(TeamRole.Member));
    }

    [TestCase("list")]
    [TestCase("change")]
    [TestCase("remove")]
    [TestCase("leave")]
    public void CancelledRequestDoesNotOpenTransaction(string action)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => { _ = Invoke(action, token: cancellation.Token); });
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    private static void AssertError(Func<Task> action, ApplicationError expected)
    {
        var error = Assert.ThrowsAsync<ApplicationErrorException>(async () => await action());
        Assert.That(error!.Error, Is.EqualTo(expected));
    }

    private Task Invoke(string action, Guid? actor = null, Guid? target = null, CancellationToken token = default)
    {
        return action switch
        {
            "list" => list.ExecuteAsync(teamId, actor ?? ownerId, token),
            "change" => change.ExecuteAsync(new ChangeMemberRoleCommand(teamId, target ?? memberId, TeamRole.Owner),
                actor ?? ownerId, token),
            "remove" => remove.ExecuteAsync(teamId, target ?? memberId, actor ?? ownerId, token),
            "leave" => leave.ExecuteAsync(teamId, actor ?? ownerId, token),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
    }

    private TeamMember Seed(Guid id, TeamRole role, bool otherTeam = false, DateTimeOffset? joinedAt = null)
    {
        var member = new TeamMember(otherTeam ? Guid.NewGuid() : teamId, id, role, joinedAt ?? JoinedAt);
        storage.Members.Add(member);
        storage.Names[id] = "Участник";
        return member;
    }

    private sealed class Storage : ITeamRepository, ITeamMemberRepository, ITeamMemberReader, ITransactionRunner
    {
        private Guid lockedTeam;
        private bool teamLocked;
        private List<TeamMember>? working;
        public List<TeamMember> Members { get; private set; } = [];
        public Dictionary<Guid, string> Names { get; } = [];
        public bool TeamExists { get; set; } = true;
        public int OwnerCountReads { get; private set; }
        public int TransactionCount { get; private set; }
        public Exception? CommitFailure { get; set; }

        public Task<IReadOnlyList<TeamMemberDetails>> ListAsync(Guid teamId, CancellationToken cancellationToken)
        {
            AssertLock(teamId);
            IReadOnlyList<TeamMemberDetails> result = working!.Where(x => x.TeamId == teamId)
                .OrderBy(x => x.JoinedAt).ThenBy(x => x.UserId)
                .Select(x => new TeamMemberDetails(x.UserId, Names[x.UserId], x.Role, x.JoinedAt)).ToArray();
            return Task.FromResult(result);
        }

        async Task<TeamMemberDetails?> ITeamMemberReader.GetAsync(Guid teamId, Guid userId,
            CancellationToken cancellationToken)
        {
            return (await ListAsync(teamId, cancellationToken)).SingleOrDefault(x => x.UserId == userId);
        }

        public async Task<bool> IsMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
        {
            return await GetAsync(teamId, userId, cancellationToken) is not null;
        }

        public Task<TeamMember?> GetAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
        {
            AssertLock(teamId);
            return Task.FromResult(working!.SingleOrDefault(x => x.TeamId == teamId && x.UserId == userId));
        }

        public Task<int> CountOwnersAsync(Guid teamId, CancellationToken cancellationToken)
        {
            AssertLock(teamId);
            OwnerCountReads++;
            return Task.FromResult(working!.Count(x => x.TeamId == teamId && x.Role == TeamRole.Owner));
        }

        public Task RemoveAsync(TeamMember member, CancellationToken cancellationToken)
        {
            AssertLock(member.TeamId);
            working!.Remove(member);
            return Task.CompletedTask;
        }

        public Task AddAsync(TeamMember entity, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<bool> LockAsync(Guid id, CancellationToken cancellationToken)
        {
            Assert.That(working, Is.Not.Null);
            lockedTeam = id;
            teamLocked = TeamExists;
            return Task.FromResult(TeamExists);
        }

        public Task AddAsync(Team entity, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
        {
            Assert.That(working, Is.Null);
            TransactionCount++;
            working = Members.Select(x => new TeamMember(x.TeamId, x.UserId, x.Role, x.JoinedAt)).ToList();
            try
            {
                var result = await action(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (CommitFailure is not null)
                    throw CommitFailure;
                Members = working;
                return result;
            }
            finally
            {
                working = null;
                teamLocked = false;
            }
        }

        private void AssertLock(Guid teamId)
        {
            Assert.That(working is not null && teamLocked, Is.True);
            Assert.That(teamId, Is.EqualTo(lockedTeam));
        }
    }
}

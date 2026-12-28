using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.UnitTests.ApplicationTests.TeamsTests;

public class TeamScenariosTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private readonly Guid userId = Guid.NewGuid();
    private CreateTeam create = null!;
    private GetTeam get = null!;
    private GetMyTeams list = null!;
    private Storage storage = null!;

    [SetUp]
    public void SetUp()
    {
        storage = new Storage();
        create = new CreateTeam(storage, storage, storage, new Clock());
        list = new GetMyTeams(storage);
        get = new GetTeam(storage);
    }

    [Test]
    public async Task Create_SavesTeamAndCreatorAsOwnerInOneTransaction()
    {
        var result = await create.ExecuteAsync(new CreateTeamCommand(" Команда разработки "), userId);
        var team = storage.Teams.Single();
        var member = storage.Members.Single();
        Assert.Multiple(() =>
        {
            Assert.That(result.Id, Is.Not.EqualTo(Guid.Empty));
            Assert.That(result.Id, Is.EqualTo(team.Id));
            Assert.That(result.Name, Is.EqualTo("Команда разработки"));
            Assert.That(result.CreatedAt, Is.EqualTo(Now));
            Assert.That(result.CurrentUserRole, Is.EqualTo(TeamRole.Owner));
            Assert.That(member.TeamId, Is.EqualTo(team.Id));
            Assert.That(member.UserId, Is.EqualTo(userId));
            Assert.That(member.Role, Is.EqualTo(TeamRole.Owner));
            Assert.That(member.JoinedAt, Is.EqualTo(Now));
            Assert.That(storage.TransactionCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Create_DuplicateNames_AreAllowedWithDifferentIds()
    {
        var first = await create.ExecuteAsync(new CreateTeamCommand("Команда"), userId);
        var second = await create.ExecuteAsync(new CreateTeamCommand(" Команда "), userId);
        Assert.That(first.Id, Is.Not.EqualTo(second.Id));
        Assert.That(storage.Teams, Has.Count.EqualTo(2));
        Assert.That(storage.Members, Has.Count.EqualTo(2));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Create_InvalidName_ReportsFieldWithoutSaving(string? name)
    {
        var error = Assert.ThrowsAsync<ApplicationValidationException>(() =>
            create.ExecuteAsync(new CreateTeamCommand(name!), userId));
        Assert.That(error!.Errors.ContainsKey("name"), Is.True);
        Assert.That(storage.Teams, Is.Empty);
        Assert.That(storage.Members, Is.Empty);
    }

    [Test]
    public void Create_LongName_IsRejected()
    {
        var error = Assert.ThrowsAsync<ApplicationValidationException>(() =>
            create.ExecuteAsync(new CreateTeamCommand(new string('a', 101)), userId));
        Assert.That(error!.Errors.ContainsKey("name"), Is.True);
        Assert.That(storage.Teams, Is.Empty);
    }

    [Test]
    public async Task Create_NameLimit_IsAppliedAfterTrim()
    {
        var result = await create.ExecuteAsync(new CreateTeamCommand(" " + new string('a', 100) + " "), userId);
        Assert.That(result.Name, Has.Length.EqualTo(100));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Create_MemberOrCommitFailure_DoesNotLeaveTeamWithoutOwner(bool memberFailure)
    {
        storage.FailMemberAdd = memberFailure;
        storage.FailCommit = !memberFailure;
        var error = Assert.ThrowsAsync<InvalidOperationException>(() =>
            create.ExecuteAsync(new CreateTeamCommand("Команда"), userId));
        Assert.That(error, Is.SameAs(storage.Failure));
        Assert.That(storage.Teams, Is.Empty);
        Assert.That(storage.Members, Is.Empty);
    }

    [Test]
    public void Create_Cancelled_DoesNotOpenTransaction()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            create.ExecuteAsync(new CreateTeamCommand("Команда"), userId, cancellation.Token));
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [Test]
    public async Task List_NoMembership_ReturnsEmptyList()
    {
        SeedTeam(Guid.NewGuid(), TeamRole.Owner);
        Assert.That(await list.ExecuteAsync(userId), Is.Empty);
    }

    [Test]
    public async Task List_FiltersByUserAndUsesCurrentRole()
    {
        var own = SeedTeam(userId, TeamRole.Owner);
        var joined = SeedTeam(userId, TeamRole.Member);
        SeedTeam(Guid.NewGuid(), TeamRole.Owner);
        var result = await list.ExecuteAsync(userId);
        Assert.That(result, Has.Count.EqualTo(2));
        Assert.That(result.Single(x => x.Id == own.Id).CurrentUserRole, Is.EqualTo(TeamRole.Owner));
        Assert.That(result.Single(x => x.Id == joined.Id).CurrentUserRole, Is.EqualTo(TeamRole.Member));
        Assert.That(storage.LastUserId, Is.EqualTo(userId));
    }

    [Test]
    public async Task List_SortsNewestFirstWithDeterministicTies()
    {
        var earlier = SeedTeam(userId, TeamRole.Owner, Now.AddDays(-1));
        var first = SeedTeam(userId, TeamRole.Member);
        var second = SeedTeam(userId, TeamRole.Owner);
        var result = await list.ExecuteAsync(userId);
        Assert.That(result.Take(2).Select(x => x.Id), Is.EqualTo(new[] { first.Id, second.Id }.OrderBy(x => x)));
        Assert.That(result.Last().Id, Is.EqualTo(earlier.Id));
    }

    [TestCase(TeamRole.Owner)]
    [TestCase(TeamRole.Member)]
    public async Task Get_MemberCanReadTeam(TeamRole role)
    {
        var team = SeedTeam(userId, role);
        Assert.That(await get.ExecuteAsync(team.Id, userId),
            Is.EqualTo(new TeamDetails(team.Id, team.Name, team.CreatedAt, role)));
    }

    [Test]
    public async Task Get_RoleIsReadFromCurrentMembershipAndResultIsSnapshot()
    {
        var team = SeedTeam(userId, TeamRole.Owner);
        var before = await get.ExecuteAsync(team.Id, userId);
        storage.Members.Single().ChangeRole(TeamRole.Member);
        team.Rename("Новое имя");
        var after = await get.ExecuteAsync(team.Id, userId);
        Assert.That(before.Name, Is.EqualTo("Команда"));
        Assert.That(before.CurrentUserRole, Is.EqualTo(TeamRole.Owner));
        Assert.That(after.Name, Is.EqualTo("Новое имя"));
        Assert.That(after.CurrentUserRole, Is.EqualTo(TeamRole.Member));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Get_MissingTeamAndNonMember_ReturnSameError(bool missing)
    {
        var teamId = missing ? Guid.NewGuid() : SeedTeam(Guid.NewGuid(), TeamRole.Owner).Id;
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => get.ExecuteAsync(teamId, userId));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.TeamNotFound));
    }

    [Test]
    public void Get_EmptyTeamId_ReportsFieldBeforeReading()
    {
        var error = Assert.ThrowsAsync<ApplicationValidationException>(() => get.ExecuteAsync(Guid.Empty, userId));
        Assert.That(error!.Errors.ContainsKey("teamId"), Is.True);
        Assert.That(storage.ReaderCalled, Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Read_Cancelled_DoesNotCallReader(bool listing)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            if (listing)
                await list.ExecuteAsync(userId, cancellation.Token);
            else
                await get.ExecuteAsync(Guid.NewGuid(), userId, cancellation.Token);
        });
        Assert.That(storage.ReaderCalled, Is.False);
    }

    [Test]
    public void EmptyCurrentUser_IsRejectedBeforePersistence()
    {
        Assert.Throws<ArgumentException>(() => create.ExecuteAsync(new CreateTeamCommand("Команда"), Guid.Empty));
        Assert.Throws<ArgumentException>(() => list.ExecuteAsync(Guid.Empty));
        Assert.ThrowsAsync<ArgumentException>(() => get.ExecuteAsync(Guid.NewGuid(), Guid.Empty));
        Assert.That(storage.TransactionCount, Is.Zero);
        Assert.That(storage.ReaderCalled, Is.False);
    }

    private Team SeedTeam(Guid memberId, TeamRole role, DateTimeOffset? createdAt = null)
    {
        var team = new Team(Guid.NewGuid(), "Команда", createdAt ?? Now);
        storage.Teams.Add(team);
        storage.Members.Add(new TeamMember(team.Id, memberId, role, team.CreatedAt));
        return team;
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    private sealed class Storage : ITeamRepository, ITeamMemberRepository, ITeamReader, ITransactionRunner
    {
        private readonly List<TeamMember> pendingMembers = [];
        private readonly List<Team> pendingTeams = [];
        private bool transactionActive;

        public List<Team> Teams { get; } = [];
        public List<TeamMember> Members { get; } = [];
        public int TransactionCount { get; private set; }
        public bool FailMemberAdd { get; set; }
        public bool FailCommit { get; set; }
        public Exception Failure { get; } = new InvalidOperationException("Storage failed");
        public bool ReaderCalled { get; private set; }
        public Guid LastUserId { get; private set; }

        public Task<TeamMember?> GetAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<int> CountOwnersAsync(Guid teamId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task RemoveAsync(TeamMember member, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task AddAsync(TeamMember entity, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.True);
            Assert.That(pendingTeams.Any(x => x.Id == entity.TeamId), Is.True);
            if (FailMemberAdd)
                throw Failure;
            pendingMembers.Add(entity);
            return Task.CompletedTask;
        }

        public Task<bool> IsMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<TeamDetails>> ListForUserAsync(Guid userId, CancellationToken cancellationToken)
        {
            ReaderCalled = true;
            LastUserId = userId;
            IReadOnlyList<TeamDetails> result = Teams.Join(Members.Where(x => x.UserId == userId),
                    team => team.Id, member => member.TeamId,
                    (team, member) => new TeamDetails(team.Id, team.Name, team.CreatedAt, member.Role))
                .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).ToArray();
            return Task.FromResult(result);
        }

        public async Task<TeamDetails?> GetForUserAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
        {
            return (await ListForUserAsync(userId, cancellationToken)).SingleOrDefault(x => x.Id == teamId);
        }

        public Task AddAsync(Team entity, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.True);
            pendingTeams.Add(entity);
            return Task.CompletedTask;
        }

        public Task<bool> LockAsync(Guid teamId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.False);
            transactionActive = true;
            TransactionCount++;
            try
            {
                var result = await action(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (FailCommit)
                    throw Failure;
                Teams.AddRange(pendingTeams);
                Members.AddRange(pendingMembers);
                return result;
            }
            finally
            {
                transactionActive = false;
                pendingTeams.Clear();
                pendingMembers.Clear();
            }
        }
    }
}

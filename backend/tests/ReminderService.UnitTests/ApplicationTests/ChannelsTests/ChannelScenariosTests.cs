using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Channels;
using ReminderService.Application.Common;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.UnitTests.ApplicationTests.ChannelsTests;

public class ChannelScenariosTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly Guid team = Guid.NewGuid();
    private readonly Guid owner = Guid.NewGuid();
    private readonly Guid member = Guid.NewGuid();
    private Storage storage = null!;
    private DeliveryChannel channel = null!;
    private ListChannels list = null!;
    private GetChannel get = null!;
    private UpdateChannel update = null!;
    private DeleteChannel delete = null!;

    [SetUp]
    public void SetUp()
    {
        storage = new Storage();
        storage.Members.Add(new(team, owner, TeamRole.Owner, Created));
        storage.Members.Add(new(team, member, TeamRole.Member, Created));
        channel = Seed(team);
        var access = new TeamAccessService(storage, storage);
        list = new(storage, access, storage);
        get = new(storage, access, storage);
        update = new(storage, access, storage);
        delete = new(storage, access, storage, new Clock());
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Read_AnyMemberSeesDisabledButNotDeletedOrOtherTeams(bool isOwner)
    {
        var actor = isOwner ? owner : member;
        channel.Disable();
        Seed(Guid.NewGuid());
        Seed(team).Delete(Created.AddDays(1));
        var newer = Seed(team, Created.AddHours(1));
        var tie = Seed(team, newer.CreatedAt);
        var result = await list.ExecuteAsync(team, actor);
        Assert.That(result.Select(x => x.Id), Is.EqualTo(new[] { newer, tie, channel }
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Select(x => x.Id)));
        var details = await get.ExecuteAsync(team, channel.Id, actor);
        Assert.That(details, Is.EqualTo(result.Single(x => x.Id == channel.Id)));
        Assert.That(details.ChatId, Is.EqualTo("-1001234567890"));
        Assert.That(details.IsEnabled, Is.False);
        Assert.That(typeof(ChannelDetails).GetProperties().Select(x => x.Name),
            Is.EquivalentTo(new[] { "Id", "Name", "Type", "ChatId", "IsEnabled", "CreatedAt" }));
    }

    [Test]
    public async Task List_EmptyTeam_ReturnsEmpty()
    {
        channel.Delete(Created);
        Assert.That(await list.ExecuteAsync(team, owner), Is.Empty);
    }

    [Test]
    public async Task Update_NameOnly_TrimsAndPreservesDestinationAndDisabledState()
    {
        channel.Disable();
        var result = await update.ExecuteAsync(new(team, channel.Id, new("  Новое имя  ")), owner);
        Assert.That(result.Name, Is.EqualTo("Новое имя"));
        Assert.That(result.IsEnabled, Is.False);
        Assert.That(result.ChatId, Is.EqualTo("-1001234567890"));
        Assert.That(result.Type, Is.EqualTo(ChannelType.Telegram));
        Assert.That(result.CreatedAt, Is.EqualTo(Created));
        Assert.That(storage.Channels.Single().Settings, Is.EqualTo(channel.Settings));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Update_StateOnly_PreservesNameAndIsRepeatable(bool enabled)
    {
        var command = new UpdateChannelCommand(team, channel.Id, IsEnabled: new(enabled));
        var first = await update.ExecuteAsync(command, owner);
        var second = await update.ExecuteAsync(command, owner);
        Assert.That(second, Is.EqualTo(first));
        Assert.That(second.IsEnabled, Is.EqualTo(enabled));
        Assert.That(second.Name, Is.EqualTo("Чат"));
    }

    [Test]
    public async Task Update_BothFields_AndMaximumTrimmedLength()
    {
        var name = new string('я', 100);
        var result = await update.ExecuteAsync(new(team, channel.Id, new(" " + name + " "), new(false)), owner);
        Assert.That(result.Name, Is.EqualTo(name));
        Assert.That(result.IsEnabled, Is.False);
    }

    [TestCase("empty")]
    [TestCase("nullName")]
    [TestCase("blank")]
    [TestCase("long")]
    [TestCase("nullState")]
    public void Update_InvalidPatch_DoesNotChangeChannel(string kind)
    {
        var command = kind switch
        {
            "empty" => new UpdateChannelCommand(team, channel.Id),
            "nullName" => new(team, channel.Id, new(null), new(false)),
            "blank" => new(team, channel.Id, new(" \t "), new(false)),
            "long" => new(team, channel.Id, new(new string('x', 101)), new(false)),
            _ => new(team, channel.Id, new("Новое имя"), new OptionalField<bool?>(null))
        };
        var error = Assert.ThrowsAsync<ApplicationValidationException>(() => update.ExecuteAsync(command, owner));
        Assert.That(error!.Errors.Keys, Does.Contain(kind == "nullState" ? "isEnabled" : "name"));
        Assert.That(storage.Channels.Single().Name, Is.EqualTo("Чат"));
        Assert.That(storage.Channels.Single().IsEnabled, Is.True);
    }

    [Test]
    public async Task Delete_IsLogicalAndRepeatableButStillChecksOwner()
    {
        await delete.ExecuteAsync(team, channel.Id, owner);
        var deleted = storage.Channels.Single();
        var date = deleted.DeletedAt;
        Assert.That(date, Is.EqualTo(Created.AddDays(3)));
        Assert.That(deleted.IsEnabled, Is.False);
        Assert.That(deleted.Settings, Is.EqualTo(channel.Settings));
        await delete.ExecuteAsync(team, channel.Id, owner);
        Assert.That(storage.Channels.Single().DeletedAt, Is.EqualTo(date));
        Error(() => delete.ExecuteAsync(team, channel.Id, member), ApplicationError.Forbidden);
        Assert.That(await list.ExecuteAsync(team, owner), Is.Empty);
        Error(() => get.ExecuteAsync(team, channel.Id, owner), ApplicationError.ChannelNotFound);
        Error(() => update.ExecuteAsync(new(team, channel.Id, new("Новое")), owner), ApplicationError.ChannelNotFound);
    }

    [TestCase("get")]
    [TestCase("update")]
    [TestCase("delete")]
    public void Resource_UnknownOrForeignChannel_IsNotFound(string action)
    {
        Error(() => Run(action, target: Guid.NewGuid()), ApplicationError.ChannelNotFound);
        Error(() => Run(action, target: Seed(Guid.NewGuid()).Id), ApplicationError.ChannelNotFound);
    }

    [TestCase("list")]
    [TestCase("get")]
    [TestCase("update")]
    [TestCase("delete")]
    public void Access_MissingTeamOrMembership_HidesTeamAndDoesNotReadChannel(string action)
    {
        Error(() => Run(action, actor: Guid.NewGuid()), ApplicationError.TeamNotFound);
        storage.TeamExists = false;
        Error(() => Run(action), ApplicationError.TeamNotFound);
        Assert.That(storage.ChannelReads, Is.Zero);
    }

    [TestCase("update")]
    [TestCase("delete")]
    public void Mutation_OrdinaryMember_IsForbiddenBeforeReadingChannel(string action)
    {
        Error(() => Run(action, actor: member), ApplicationError.Forbidden);
        Assert.That(storage.ChannelReads, Is.Zero);
    }

    [TestCase("list")]
    [TestCase("get")]
    [TestCase("update")]
    [TestCase("delete")]
    public void InvalidTeam_IsValidationError(string action)
    {
        var error = Assert.ThrowsAsync<ApplicationValidationException>(() => Run(action, teamId: Guid.Empty));
        Assert.That(error!.Errors.Keys, Does.Contain("teamId"));
    }

    [TestCase("get")]
    [TestCase("update")]
    [TestCase("delete")]
    public void InvalidChannel_IsValidationError(string action)
    {
        var error = Assert.ThrowsAsync<ApplicationValidationException>(() => Run(action, target: Guid.Empty));
        Assert.That(error!.Errors.Keys, Does.Contain("channelId"));
    }

    [TestCase("list")]
    [TestCase("get")]
    [TestCase("update")]
    [TestCase("delete")]
    public void Cancellation_IsPropagatedBeforeReadingChannel(string action)
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.ThrowsAsync<OperationCanceledException>(() => Run(action, token: source.Token));
        Assert.That(storage.ChannelReads, Is.Zero);
    }

    [TestCase("update")]
    [TestCase("delete")]
    public void CommitFailure_DoesNotExposeOrPersistMutation(string action)
    {
        storage.FailCommit = true;
        Assert.ThrowsAsync<InvalidOperationException>(() => Run(action));
        Assert.That(storage.Channels.Single().Name, Is.EqualTo("Чат"));
        Assert.That(storage.Channels.Single().IsEnabled, Is.True);
        Assert.That(storage.Channels.Single().DeletedAt, Is.Null);
    }

    private Task Run(string action, Guid? actor = null, Guid? target = null, Guid? teamId = null, CancellationToken token = default) => action switch
    {
        "list" => list.ExecuteAsync(teamId ?? team, actor ?? owner, token),
        "get" => get.ExecuteAsync(teamId ?? team, target ?? channel.Id, actor ?? owner, token),
        "update" => update.ExecuteAsync(new(teamId ?? team, target ?? channel.Id, new("Изменено"), new(false)), actor ?? owner, token),
        _ => delete.ExecuteAsync(teamId ?? team, target ?? channel.Id, actor ?? owner, token)
    };

    private static void Error(Func<Task> action, ApplicationError expected)
        => Assert.That(Assert.ThrowsAsync<ApplicationErrorException>(async () => await action())!.Error, Is.EqualTo(expected));

    private DeliveryChannel Seed(Guid teamId, DateTimeOffset? created = null)
    {
        var value = new DeliveryChannel(Guid.NewGuid(), teamId, "Чат", ChannelType.Telegram,
            "{\"chatId\":\"-1001234567890\",\"internal\":\"not for response\"}", created ?? Created);
        storage.Channels.Add(value);
        return value;
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Created.AddDays(3);
    }

    private sealed class Storage : ITeamRepository, ITeamMemberRepository, IDeliveryChannelRepository,
        IDeliveryChannelReader, ITransactionRunner
    {
        public List<DeliveryChannel> Channels { get; private set; } = [];
        public List<TeamMember> Members { get; } = [];
        public bool TeamExists { get; set; } = true;
        public bool FailCommit { get; set; }
        public int ChannelReads { get; private set; }
        private Guid? lockedTeam;
        private List<DeliveryChannel>? working;

        public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
        {
            working = Channels.Select(Clone).ToList();
            try
            {
                var result = await action(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (FailCommit) throw new InvalidOperationException("Commit failed");
                Channels = working;
                return result;
            }
            finally { working = null; lockedTeam = null; }
        }

        private static DeliveryChannel Clone(DeliveryChannel value)
        {
            var copy = new DeliveryChannel(value.Id, value.TeamId, value.Name, value.Type, value.Settings, value.CreatedAt);
            if (!value.IsEnabled) copy.Disable();
            if (value.DeletedAt.HasValue) copy.Delete(value.DeletedAt.Value);
            return copy;
        }

        public Task<bool> LockAsync(Guid id, CancellationToken cancellationToken)
        {
            Assert.That(working, Is.Not.Null);
            lockedTeam = id;
            return Task.FromResult(TeamExists);
        }

        private void AssertLock(Guid teamId)
        {
            Assert.That(working, Is.Not.Null);
            Assert.That(lockedTeam, Is.EqualTo(teamId));
        }

        public Task<TeamMember?> GetAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
        {
            AssertLock(teamId);
            return Task.FromResult(Members.SingleOrDefault(x => x.TeamId == teamId && x.UserId == userId));
        }
        public async Task<bool> IsMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
            => await GetAsync(teamId, userId, cancellationToken) is not null;

        public Task<DeliveryChannel?> GetForTeamUpdateAsync(Guid teamId, Guid channelId, CancellationToken cancellationToken, bool includeDeleted = false)
        {
            AssertLock(teamId);
            ChannelReads++;
            return Task.FromResult(working!.SingleOrDefault(x => x.TeamId == teamId && x.Id == channelId
                && (includeDeleted || !x.DeletedAt.HasValue)));
        }
        public Task<IReadOnlyList<ChannelDetails>> ListForTeamAsync(Guid teamId, CancellationToken cancellationToken)
        {
            AssertLock(teamId);
            ChannelReads++;
            IReadOnlyList<ChannelDetails> result = working!.Where(x => x.TeamId == teamId && !x.DeletedAt.HasValue)
                .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Select(ChannelDetails.From).ToArray();
            return Task.FromResult(result);
        }
        public async Task<ChannelDetails?> GetForTeamAsync(Guid teamId, Guid channelId, CancellationToken cancellationToken)
            => (await ListForTeamAsync(teamId, cancellationToken)).SingleOrDefault(x => x.Id == channelId);

        public Task AddAsync(Team entity, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task AddAsync(TeamMember entity, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task RemoveAsync(TeamMember member, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<int> CountOwnersAsync(Guid teamId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<DeliveryChannel>> ListActiveAsync(Guid teamId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> HasActiveAsync(Guid teamId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}

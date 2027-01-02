using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Application.Abstractions.Persistence.Channels.Telegram;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Application.Abstractions.Telegram;
using ReminderService.Application.Channels.Telegram;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.UnitTests.ApplicationTests.ChannelsTests;

public class TelegramConnectionTests
{
    private static readonly string Secret = new('A', 43);
    private static readonly DateTimeOffset Created = new(2026, 12, 5, 0, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Webhook_OnlyFirstValidGroupIsStored_AndLinkIsOnlyReturnedAtCreation()
    {
        var fixture = new Fixture();
        var started = await fixture.Start();
        Assert.That(started.ConnectUrl, Is.EqualTo($"https://t.me/kalert_bot?startgroup={Secret}"));
        Assert.That(fixture.Request!.TokenHash, Is.EqualTo("hash"));
        var select = fixture.Select;
        await select.ExecuteAsync(-1, "private", "Личный чат", $"/start@kalert_bot {Secret}");
        await select.ExecuteAsync(-2, "group", "Чужой бот", $"/start@other_bot {Secret}");
        await select.ExecuteAsync(-3, "group", "Лишний аргумент", $"/start@kalert_bot {Secret} extra");
        Assert.That((await fixture.Get(started.Id)).Status, Is.EqualTo(ChatConnectionStatus.WaitingForChat));

        await select.ExecuteAsync(-4, "supergroup", "Первая группа", $"/start@KAlert_Bot {Secret}");
        await select.ExecuteAsync(-4, "supergroup", "Новое название", $"/start@kalert_bot {Secret}");
        await select.ExecuteAsync(-5, "group", "Другая группа", $"/start@kalert_bot {Secret}");
        var details = await fixture.Get(started.Id);
        Assert.That(details.Status, Is.EqualTo(ChatConnectionStatus.WaitingForConfirmation));
        Assert.That(details.ChatId, Is.EqualTo("-4"));
        Assert.That(details.ChatTitle, Is.EqualTo("Первая группа"));
        Assert.That(fixture.Channels, Is.Empty);
    }

    [Test]
    public async Task ParallelConfirmation_LateSuccessCommitsAndRepeatsWithoutProbe()
    {
        var fixture = new Fixture();
        var started = await fixture.StartWithChat();
        fixture.UtcNow = started.ExpiresAt.AddTicks(-1);
        fixture.BlockProbe = true;

        var first = fixture.Confirm(started.Id);
        await fixture.ProbeEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            var second = fixture.Confirm(started.Id);
            fixture.UtcNow = started.ExpiresAt.AddSeconds(5);
            fixture.ReleaseProbe.TrySetResult();
            var ids = await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.That(ids, Is.All.EqualTo(fixture.Channels.Single().Id));
            Assert.That(fixture.ProbeCount, Is.EqualTo(1));
            var details = await fixture.Get(started.Id);
            Assert.That(details.Status, Is.EqualTo(ChatConnectionStatus.Completed));
            Assert.That(details.CompletedAt, Is.EqualTo(fixture.UtcNow));
        }
        finally
        {
            fixture.ReleaseProbe.TrySetResult();
        }
    }

    [TestCase(TelegramProbeResult.ChatUnavailable, ApplicationError.TelegramChatUnavailable)]
    [TestCase(TelegramProbeResult.TemporarilyUnavailable, ApplicationError.TelegramTemporarilyUnavailable)]
    public async Task FailedProbe_DoesNotComplete_AndExpiredRetryDoesNotSend(
        TelegramProbeResult result, ApplicationError error)
    {
        var fixture = new Fixture { ProbeResult = result };
        var started = await fixture.StartWithChat();
        AssertError(() => fixture.Confirm(started.Id), error);
        Assert.That(fixture.Channels, Is.Empty);
        Assert.That(fixture.Request!.CompletedAt, Is.Null);
        fixture.UtcNow = started.ExpiresAt;
        AssertError(() => fixture.Confirm(started.Id), ApplicationError.ConnectionRequestExpired);
        Assert.That(fixture.ProbeCount, Is.EqualTo(1));
    }

    [Test]
    public async Task Confirmation_ReusesDisabledChannelAndChecksInitiatorAfterCompletion()
    {
        var fixture = new Fixture();
        var started = await fixture.StartWithChat();
        var channel = new DeliveryChannel(Guid.NewGuid(), fixture.TeamId, "Канал", ChannelType.Telegram,
            """{"chatId":"-4"}""", Created);
        channel.Disable();
        fixture.Channels.Add(channel);
        Assert.That(await fixture.Confirm(started.Id), Is.EqualTo(channel.Id));
        Assert.That(fixture.Channels.Single().IsEnabled, Is.False);
        AssertError(() => fixture.Confirm(started.Id, fixture.OtherOwner), ApplicationError.Forbidden);
        Assert.That(fixture.ProbeCount, Is.EqualTo(1));
    }

    private static void AssertError(Func<Task> action, ApplicationError expected)
    {
        Assert.That(Assert.ThrowsAsync<ApplicationErrorException>(async () => await action())!.Error,
            Is.EqualTo(expected));
    }

    private sealed class Fixture : TimeProvider, ITransactionRunner, ITelegramConfirmationLock, ITeamRepository,
        ITeamMemberRepository, ITelegramChatConnectionRequestRepository, ITelegramChannelReader,
        IDeliveryChannelRepository,
        ITelegramConnectionProbe, ISecretTokenService
    {
        private readonly SemaphoreSlim confirmation = new(1);
        private readonly TelegramConnectionOptions options = new("kalert_bot");
        private readonly Guid owner = Guid.NewGuid();
        private bool inTransaction;
        public Guid TeamId { get; } = Guid.NewGuid();
        public Guid OtherOwner { get; } = Guid.NewGuid();
        public DateTimeOffset UtcNow { get; set; } = Created;
        public TelegramChatConnectionRequest? Request { get; private set; }
        public List<DeliveryChannel> Channels { get; } = [];
        public TelegramProbeResult ProbeResult { get; init; }
        public int ProbeCount { get; private set; }
        public bool BlockProbe { get; set; }
        public TaskCompletionSource ProbeEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ReleaseProbe { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public SelectTelegramChat Select => new(this, this, this, options, this);
        private TeamAccessService Access => new(this, this);

        public Task<IReadOnlyList<DeliveryChannel>> ListForTeamAsync(Guid teamId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<DeliveryChannel?> GetForTeamAsync(Guid teamId, Guid channelId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<DeliveryChannel?> GetForTeamUpdateAsync(Guid teamId, Guid channelId,
            CancellationToken cancellationToken, bool includeDeleted = false)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<DeliveryChannel>> ListActiveAsync(Guid teamId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<bool> HasActiveAsync(Guid teamId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task AddAsync(DeliveryChannel channel, CancellationToken ct)
        {
            Assert.That(inTransaction, Is.True);
            Channels.Add(channel);
            return Task.CompletedTask;
        }

        public string GenerateToken()
        {
            return Secret;
        }

        public string HashToken(string token)
        {
            return token == Secret ? "hash" : "unknown";
        }

        public Task<bool> IsMemberAsync(Guid team, Guid user, CancellationToken ct)
        {
            return Task.FromResult(team == TeamId && (user == owner || user == OtherOwner));
        }

        public async Task<TeamMember?> GetAsync(Guid team, Guid user, CancellationToken ct)
        {
            return await IsMemberAsync(team, user, ct) ? new TeamMember(team, user, TeamRole.Owner, Created) : null;
        }

        public Task AddAsync(TeamMember member, CancellationToken ct)
        {
            throw new NotSupportedException();
        }

        public Task RemoveAsync(TeamMember member, CancellationToken ct)
        {
            throw new NotSupportedException();
        }

        public Task<int> CountOwnersAsync(Guid team, CancellationToken ct)
        {
            throw new NotSupportedException();
        }

        public Task<bool> LockAsync(Guid id, CancellationToken ct)
        {
            return Task.FromResult(id == TeamId);
        }

        public Task AddAsync(Team team, CancellationToken ct)
        {
            throw new NotSupportedException();
        }

        public Task<DeliveryChannel?> FindByChatIdAsync(Guid team, long chat, CancellationToken ct)
        {
            Assert.That(inTransaction, Is.True);
            Assert.That(chat, Is.EqualTo(-4));
            return Task.FromResult(Channels.SingleOrDefault(x => x.TeamId == team && x.DeletedAt == null));
        }

        public Task AddAsync(TelegramChatConnectionRequest request, CancellationToken ct)
        {
            Assert.That(inTransaction, Is.True);
            Request = request;
            return Task.CompletedTask;
        }

        public Task<TelegramChatConnectionRequest?> GetForTeamUpdateAsync(Guid team, Guid request, CancellationToken ct)
        {
            return Task.FromResult(Request?.Id == request && Request.TeamId == team ? Request : null);
        }

        public Task<TelegramChatConnectionRequest?> GetByTokenHashForUpdateAsync(string hash, CancellationToken ct)
        {
            return Task.FromResult(Request?.TokenHash == hash ? Request : null);
        }

        public async Task<T> RunAsync<T>(Guid requestId, Func<CancellationToken, Task<T>> action,
            CancellationToken cancellationToken)
        {
            await confirmation.WaitAsync(cancellationToken);
            try
            {
                return await action(cancellationToken);
            }
            finally
            {
                confirmation.Release();
            }
        }

        public async Task<TelegramProbeResult> SendTestMessageAsync(long chatId, CancellationToken cancellationToken)
        {
            Assert.That(inTransaction, Is.False);
            Assert.That(chatId, Is.EqualTo(-4));
            ProbeCount++;
            ProbeEntered.TrySetResult();
            if (BlockProbe)
                await ReleaseProbe.Task.WaitAsync(cancellationToken);
            return ProbeResult;
        }

        public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
        {
            Assert.That(inTransaction, Is.False);
            inTransaction = true;
            try
            {
                return await action(cancellationToken);
            }
            finally
            {
                inTransaction = false;
            }
        }

        public override DateTimeOffset GetUtcNow()
        {
            return UtcNow;
        }

        public Task<StartedChatConnection> Start()
        {
            return new StartChatConnection(this, Access, this, this, options, this).ExecuteAsync(TeamId, owner);
        }

        public Task<ChatConnectionDetails> Get(Guid id)
        {
            return new GetChatConnection(this, Access, this, this).ExecuteAsync(TeamId, id, owner);
        }

        public Task<Guid> Confirm(Guid id, Guid? actor = null)
        {
            return new ConfirmChatConnection(this, this, this, this, Access, this, this, this, this)
                .ExecuteAsync(TeamId, id, actor ?? owner);
        }

        public async Task<StartedChatConnection> StartWithChat()
        {
            var started = await Start();
            await Select.ExecuteAsync(-4, "group", "Группа", $"/start@kalert_bot {Secret}");
            return started;
        }
    }
}

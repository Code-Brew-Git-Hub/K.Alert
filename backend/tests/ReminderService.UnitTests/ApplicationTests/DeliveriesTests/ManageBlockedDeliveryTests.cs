using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Deliveries;
using ReminderService.Application.Errors;
using ReminderService.Application.Teams;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.UnitTests.ApplicationTests.DeliveriesTests;

public class ManageBlockedDeliveryTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = CreatedAt.AddHours(1);
    private readonly Guid teamId = Guid.NewGuid();
    private readonly Guid userId = Guid.NewGuid();
    private CancelBlockedDelivery cancel = null!;
    private Clock clock = null!;
    private ResumeBlockedDelivery resume = null!;
    private Storage storage = null!;

    [SetUp]
    public void SetUp()
    {
        var delivery = NewDelivery();
        var token = Guid.NewGuid();
        delivery.Claim(Guid.NewGuid(), CreatedAt.AddMinutes(1), CreatedAt);
        delivery.Claim(Guid.NewGuid(), CreatedAt.AddMinutes(2), CreatedAt.AddMinutes(1));
        delivery.Claim(token, CreatedAt.AddMinutes(3), CreatedAt.AddMinutes(2));
        delivery.Block(token, "Бот не может писать в чат", CreatedAt.AddMinutes(2).AddSeconds(1));
        storage = new Storage { Saved = delivery, DeliveryTeamId = teamId };
        clock = new Clock();
        var access = new TeamAccessService(storage, storage);
        resume = new ResumeBlockedDelivery(storage, access, storage, clock);
        cancel = new CancelBlockedDelivery(storage, access, storage, clock);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Execute_BlockedDelivery_SavesTransitionAndReturnsPublicDetails(bool shouldResume)
    {
        var before = storage.Saved!;
        var result = await Execute(shouldResume);
        var saved = storage.Saved!;
        Assert.Multiple(() =>
        {
            Assert.That(storage.Committed, Is.True);
            Assert.That(result.Id, Is.EqualTo(before.Id));
            Assert.That(result.ChannelId, Is.EqualTo(before.ChannelId));
            Assert.That(result.ChannelName, Is.EqualTo(storage.ChannelName));
            Assert.That(result.ChannelType, Is.EqualTo(ChannelType.Telegram));
            Assert.That(result.ChatId, Is.EqualTo("-1001234567890"));
            Assert.That(result.AttemptCount, Is.EqualTo(3));
            Assert.That(result.Status, Is.EqualTo(shouldResume ? DeliveryStatus.Pending : DeliveryStatus.Cancelled));
            Assert.That(result.NextAttemptAt, Is.EqualTo(shouldResume ? Now : null));
            Assert.That(result.LastError, Is.EqualTo(shouldResume ? null : before.LastError));
            Assert.That(result.SentAt, Is.Null);
            Assert.That(result.ExternalMessageId, Is.Null);
            Assert.That(result.CreatedAt, Is.EqualTo(before.CreatedAt));
            Assert.That(result.UpdatedAt, Is.EqualTo(Now));
            Assert.That(saved.ClaimToken, Is.Null);
            Assert.That(saved.LeaseUntil, Is.Null);
            Assert.That(saved.DestinationSnapshot, Is.EqualTo(before.DestinationSnapshot));
            Assert.That(saved.OccurrenceId, Is.EqualTo(before.OccurrenceId));
            Assert.That(storage.CheckedUserId, Is.EqualTo(userId));
        });
    }

    [Test]
    public async Task Cancel_RepeatedRequest_PreservesTimestampAndError()
    {
        var first = await Execute(false);
        clock.Now = Now.AddDays(1);
        var second = await Execute(false);
        Assert.That(second, Is.EqualTo(first));
    }

    [Test]
    public async Task Resume_RepeatedRequest_RejectsPendingState()
    {
        await Execute(true);
        AssertDomainError(true);
        Assert.That(storage.Saved!.UpdatedAt, Is.EqualTo(Now));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task OppositeActionAfterTransition_RejectsNewState(bool firstResume)
    {
        await Execute(firstResume);
        AssertDomainError(!firstResume);
    }

    [TestCase(true, DeliveryStatus.Pending)]
    [TestCase(true, DeliveryStatus.Processing)]
    [TestCase(true, DeliveryStatus.RetryScheduled)]
    [TestCase(true, DeliveryStatus.Sent)]
    [TestCase(true, DeliveryStatus.Cancelled)]
    [TestCase(false, DeliveryStatus.Pending)]
    [TestCase(false, DeliveryStatus.Processing)]
    [TestCase(false, DeliveryStatus.RetryScheduled)]
    [TestCase(false, DeliveryStatus.Sent)]
    public void Execute_UnavailableState_ThrowsWithoutChanges(bool shouldResume, DeliveryStatus status)
    {
        var delivery = NewDelivery();
        if (status != DeliveryStatus.Pending)
        {
            var token = Guid.NewGuid();
            delivery.Claim(token, Now.AddMinutes(5), CreatedAt);
            switch (status)
            {
                case DeliveryStatus.RetryScheduled:
                    delivery.ScheduleRetry(token, "Ошибка", Now.AddMinutes(1), CreatedAt.AddMinutes(1));
                    break;
                case DeliveryStatus.Sent:
                    delivery.MarkSent(token, CreatedAt.AddMinutes(1), CreatedAt.AddMinutes(1), "155");
                    break;
                case DeliveryStatus.Cancelled:
                    delivery.Block(token, "Ошибка", CreatedAt.AddMinutes(1));
                    delivery.Cancel(CreatedAt.AddMinutes(2));
                    break;
            }
        }

        storage.Saved = delivery;
        AssertDomainError(shouldResume);
        Assert.That(storage.Saved.Status, Is.EqualTo(status));
    }

    [TestCase(true, false, true)]
    [TestCase(false, false, true)]
    [TestCase(true, true, false)]
    [TestCase(false, true, false)]
    public void Execute_TeamUnavailable_HidesDelivery(bool shouldResume, bool teamExists, bool isMember)
    {
        storage.TeamExists = teamExists;
        storage.IsMember = isMember;
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => Execute(shouldResume));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.TeamNotFound));
        Assert.That(storage.DeliveryRead, Is.False);
        Assert.That(storage.Saved!.Status, Is.EqualTo(DeliveryStatus.Blocked));
    }

    [TestCase(true, true)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(false, false)]
    public void Execute_MissingOrOtherTeamDelivery_ReportsNotFound(bool shouldResume, bool missing)
    {
        var id = storage.Saved!.Id;
        if (missing)
            storage.Saved = null;
        else
            storage.DeliveryTeamId = Guid.NewGuid();
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => Execute(shouldResume, id));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.DeliveryNotFound));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Execute_InvalidDeliveryId_ReportsField(bool shouldResume)
    {
        var error = Assert.Throws<ApplicationValidationException>(() => Execute(shouldResume, Guid.Empty));
        Assert.That(error!.Errors.ContainsKey("deliveryId"), Is.True);
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Execute_InvalidTeamId_ReportsField(bool shouldResume)
    {
        var error = Assert.ThrowsAsync<ApplicationValidationException>(() => shouldResume
            ? resume.ExecuteAsync(Guid.Empty, storage.Saved!.Id, userId)
            : cancel.ExecuteAsync(Guid.Empty, storage.Saved!.Id, userId));
        Assert.That(error!.Errors.ContainsKey("teamId"), Is.True);
        Assert.That(storage.DeliveryRead, Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Execute_Cancelled_DoesNotOpenTransaction(bool shouldResume)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => Execute(shouldResume, cancellationToken: cancellation.Token));
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Execute_CommitFailure_PreservesBlockedState(bool shouldResume)
    {
        storage.CommitFailure = new InvalidOperationException("Commit failed");
        var error = Assert.ThrowsAsync<InvalidOperationException>(() => Execute(shouldResume));
        Assert.That(error, Is.SameAs(storage.CommitFailure));
        Assert.That(storage.Saved!.Status, Is.EqualTo(DeliveryStatus.Blocked));
        Assert.That(storage.Saved.ClaimToken, Is.Not.Null);
    }

    [Test]
    public async Task Resume_DeletedChannelWithDifferentSettings_UsesStoredDestination()
    {
        var channel = new DeliveryChannel(storage.Saved!.ChannelId, teamId, "Новое имя чата", ChannelType.Telegram,
            "{\"chatId\":\"-1009999999999\"}", CreatedAt);
        channel.Delete(Now);
        storage.SourceChannel = channel;
        var result = await Execute(true);
        Assert.That(result.ChatId, Is.EqualTo("-1001234567890"));
        Assert.That(result.ChannelName, Is.EqualTo("Новое имя чата"));
        Assert.That(channel.DeletedAt, Is.Not.Null);
    }

    private void AssertDomainError(bool shouldResume)
    {
        var error = Assert.ThrowsAsync<DomainRuleException>(() => Execute(shouldResume));
        Assert.That(error!.Error, Is.EqualTo(DomainError.InvalidDeliveryState));
    }

    private Task<DeliveryDetails> Execute(bool shouldResume, Guid? id = null,
        CancellationToken cancellationToken = default)
    {
        return shouldResume
            ? resume.ExecuteAsync(teamId, id ?? storage.Saved!.Id, userId, cancellationToken)
            : cancel.ExecuteAsync(teamId, id ?? storage.Saved!.Id, userId, cancellationToken);
    }

    private static Delivery NewDelivery()
    {
        return new Delivery(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            ChannelType.Telegram, "{\"chatId\":\"-1001234567890\"}", CreatedAt);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = ManageBlockedDeliveryTests.Now;

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    private sealed class Storage : ITeamRepository, ITeamMemberRepository, IDeliveryRepository, ITransactionRunner
    {
        private Guid lockedTeamId;
        private bool teamLocked;
        private bool transactionActive;
        private Delivery? working;

        public Delivery? Saved { get; set; }
        public Guid DeliveryTeamId { get; set; }
        public DeliveryChannel? SourceChannel { get; set; }
        public string ChannelName => SourceChannel?.Name ?? "Текущее имя канала";
        public bool TeamExists { get; set; } = true;
        public bool IsMember { get; set; } = true;
        public bool DeliveryRead { get; private set; }
        public Guid CheckedUserId { get; private set; }
        public bool Committed { get; private set; }
        public int TransactionCount { get; private set; }
        public Exception? CommitFailure { get; set; }

        public Task<DeliveryForManagement?> GetForTeamUpdateAsync(
            Guid teamId, Guid deliveryId, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive && teamLocked && IsMember, Is.True);
            Assert.That(teamId, Is.EqualTo(lockedTeamId));
            DeliveryRead = true;
            var result = working?.Id == deliveryId && DeliveryTeamId == teamId
                ? new DeliveryForManagement(working, ChannelName)
                : null;
            return Task.FromResult(result);
        }

        public Task<Delivery?> GetForUpdateAsync(Guid deliveryId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<DeliveryForClaim>> ListReadyForUpdateAsync(
            DateTimeOffset readyAt, int maxCount, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task AddAsync(Delivery delivery, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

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
            throw new NotSupportedException();
        }

        public Task<bool> IsMemberAsync(Guid id, Guid currentUserId, CancellationToken cancellationToken)
        {
            Assert.That(teamLocked, Is.True);
            Assert.That(id, Is.EqualTo(lockedTeamId));
            CheckedUserId = currentUserId;
            return Task.FromResult(IsMember);
        }

        public Task AddAsync(Team entity, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<bool> LockAsync(Guid id, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.True);
            teamLocked = TeamExists;
            lockedTeamId = id;
            return Task.FromResult(TeamExists);
        }

        public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.False);
            TransactionCount++;
            transactionActive = true;
            working = Saved is null ? null : Copy(Saved);
            try
            {
                var result = await action(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (CommitFailure is not null)
                    throw CommitFailure;
                Saved = working;
                Committed = true;
                return result;
            }
            finally
            {
                working = null;
                teamLocked = false;
                transactionActive = false;
            }
        }

        private static Delivery Copy(Delivery source)
        {
            var copy = new Delivery(source.Id, source.OccurrenceId, source.ChannelId,
                source.ChannelTypeSnapshot, source.DestinationSnapshot, source.CreatedAt);
            foreach (var property in typeof(Delivery).GetProperties().Where(x => x.CanWrite))
                property.SetValue(copy, property.GetValue(source));
            return copy;
        }
    }
}

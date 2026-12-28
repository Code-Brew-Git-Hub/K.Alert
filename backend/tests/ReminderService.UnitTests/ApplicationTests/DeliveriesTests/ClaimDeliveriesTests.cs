using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Deliveries;
using ReminderService.Application.Errors;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.UnitTests.ApplicationTests.DeliveriesTests;

public class ClaimDeliveriesTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = CreatedAt.AddHours(1);
    private Clock clock = null!;
    private ClaimDeliveries scenario = null!;
    private Storage storage = null!;

    [SetUp]
    public void SetUp()
    {
        storage = new Storage();
        clock = new Clock();
        scenario = new ClaimDeliveries(storage, storage, clock, new DeliveryClaimOptions());
    }

    [Test]
    public async Task Execute_EmptyQueue_ReturnsEmptyList()
    {
        Assert.That(await scenario.ExecuteAsync(), Is.Empty);
        Assert.That(storage.Committed, Is.True);
    }

    [Test]
    public async Task Execute_PendingDelivery_ReturnsSnapshotsAndSavesClaim()
    {
        var entry = Entry();
        storage.Entries.Add(entry);
        var result = (await scenario.ExecuteAsync()).Single();
        var saved = storage.Entries.Single().Delivery;
        Assert.Multiple(() =>
        {
            Assert.That(storage.Committed, Is.True);
            Assert.That(result.DeliveryId, Is.EqualTo(entry.Delivery.Id));
            Assert.That(result.OccurrenceId, Is.EqualTo(entry.Occurrence.Id));
            Assert.That(result.ScheduledAt, Is.EqualTo(entry.Occurrence.ScheduledAt));
            Assert.That(result.TitleSnapshot, Is.EqualTo(entry.Occurrence.TitleSnapshot));
            Assert.That(result.TextSnapshot, Is.EqualTo(entry.Occurrence.TextSnapshot));
            Assert.That(result.Destination, Is.EqualTo(entry.Delivery.DestinationSnapshot));
            Assert.That(result.ChannelType, Is.EqualTo(entry.Delivery.ChannelTypeSnapshot));
            Assert.That(result.AttemptCount, Is.EqualTo(1));
            Assert.That(result.ClaimToken, Is.Not.EqualTo(Guid.Empty));
            Assert.That(result.LeaseUntil, Is.EqualTo(Now.AddMinutes(5)));
            Assert.That(saved.Status, Is.EqualTo(DeliveryStatus.Processing));
            Assert.That(saved.ClaimToken, Is.EqualTo(result.ClaimToken));
            Assert.That(saved.LeaseUntil, Is.EqualTo(result.LeaseUntil));
            Assert.That(saved.UpdatedAt, Is.EqualTo(Now));
            Assert.That(saved.NextAttemptAt, Is.Null);
        });
    }

    [Test]
    public async Task Execute_DefaultLimit_ClaimsOneAndNextCallClaimsDifferentDelivery()
    {
        storage.Entries.AddRange([Entry(), Entry()]);
        var first = (await scenario.ExecuteAsync()).Single();
        var second = (await scenario.ExecuteAsync()).Single();
        Assert.That(first.DeliveryId, Is.Not.EqualTo(second.DeliveryId));
        Assert.That(first.ClaimToken, Is.Not.EqualTo(second.ClaimToken));
        Assert.That(await scenario.ExecuteAsync(), Is.Empty);
    }

    [Test]
    public async Task Execute_Batch_SortsByScheduledTimeThenIdAndRespectsLimit()
    {
        storage.Entries.AddRange(Enumerable.Range(0, 12).Select(i => Entry(CreatedAt.AddMinutes(i % 3))));
        var expected = storage.Entries.OrderBy(x => x.Occurrence.ScheduledAt)
            .ThenBy(x => x.Delivery.Id).Take(10).Select(x => x.Delivery.Id).ToArray();
        var result = await scenario.ExecuteAsync(10);
        Assert.That(result.Select(x => x.DeliveryId), Is.EqualTo(expected));
        Assert.That(result.Select(x => x.ClaimToken).Distinct().Count(), Is.EqualTo(10));
        Assert.That(storage.Entries.Count(x => x.Delivery.Status == DeliveryStatus.Pending), Is.EqualTo(2));
    }

    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(11)]
    public void Execute_InvalidLimit_ReportsValidationErrorBeforeTransaction(int maxCount)
    {
        var error = Assert.Throws<ApplicationValidationException>(() => scenario.ExecuteAsync(maxCount));
        Assert.That(error!.Errors.ContainsKey("maxCount"), Is.True);
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(1)]
    public async Task Execute_RetryTime_RespectsBoundaryAndPreservesError(int seconds)
    {
        var entry = Entry();
        var token = Guid.NewGuid();
        entry.Delivery.Claim(token, Now.AddMinutes(1), entry.Delivery.CreatedAt);
        entry.Delivery.ScheduleRetry(token, "Временная ошибка", Now.AddSeconds(seconds),
            entry.Delivery.CreatedAt.AddSeconds(1));
        storage.Entries.Add(entry);
        var result = await scenario.ExecuteAsync();
        Assert.That(result.Count, Is.EqualTo(seconds <= 0 ? 1 : 0));
        Assert.That(storage.Entries.Single().Delivery.LastError, Is.EqualTo("Временная ошибка"));
        if (seconds <= 0)
        {
            Assert.That(result.Single().AttemptCount, Is.EqualTo(2));
            Assert.That(result.Single().ClaimToken, Is.Not.EqualTo(token));
        }
    }

    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(1)]
    public async Task Execute_LeaseExpiration_ReclaimsWithNewToken(int seconds)
    {
        var entry = Entry();
        var oldToken = Guid.NewGuid();
        entry.Delivery.Claim(oldToken, Now.AddSeconds(seconds), entry.Delivery.CreatedAt);
        storage.Entries.Add(entry);
        var result = await scenario.ExecuteAsync();
        Assert.That(result.Count, Is.EqualTo(seconds <= 0 ? 1 : 0));
        if (seconds <= 0)
        {
            Assert.That(result.Single().ClaimToken, Is.Not.EqualTo(oldToken));
            Assert.That(result.Single().AttemptCount, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task Execute_PendingInFuture_IsNotClaimed()
    {
        storage.Entries.Add(Entry(createdAt: Now.AddSeconds(1)));
        Assert.That(await scenario.ExecuteAsync(), Is.Empty);
    }

    [TestCase(DeliveryStatus.Sent)]
    [TestCase(DeliveryStatus.Blocked)]
    [TestCase(DeliveryStatus.Cancelled)]
    public async Task Execute_UnavailableStatus_IsNotClaimed(DeliveryStatus status)
    {
        var entry = Entry();
        var token = Guid.NewGuid();
        entry.Delivery.Claim(token, Now.AddMinutes(1), entry.Delivery.CreatedAt);
        if (status == DeliveryStatus.Sent)
        {
            entry.Delivery.MarkSent(token, CreatedAt.AddMinutes(20), CreatedAt.AddMinutes(20));
        }
        else
        {
            entry.Delivery.Block(token, "Нет доступа", CreatedAt.AddMinutes(20));
            if (status == DeliveryStatus.Cancelled)
                entry.Delivery.Cancel(CreatedAt.AddMinutes(21));
        }

        storage.Entries.Add(entry);
        Assert.That(await scenario.ExecuteAsync(), Is.Empty);
    }

    [Test]
    public async Task Execute_SelectionTakesTime_LeaseStartsAfterSelection()
    {
        storage.Entries.Add(Entry());
        storage.AfterSelection = () => clock.Now = Now.AddMinutes(2);
        var result = (await scenario.ExecuteAsync()).Single();
        Assert.That(result.LeaseUntil, Is.EqualTo(Now.AddMinutes(7)));
    }

    [Test]
    public async Task Execute_ConfiguredLeaseDuration_IsUsed()
    {
        storage.Entries.Add(Entry());
        scenario = new ClaimDeliveries(storage, storage, clock,
            new DeliveryClaimOptions { LeaseDuration = TimeSpan.FromMinutes(3) });
        Assert.That((await scenario.ExecuteAsync()).Single().LeaseUntil, Is.EqualTo(Now.AddMinutes(3)));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Execute_InvalidLeaseConfiguration_DoesNotOpenTransaction(int seconds)
    {
        scenario = new ClaimDeliveries(storage, storage, clock,
            new DeliveryClaimOptions { LeaseDuration = TimeSpan.FromSeconds(seconds) });
        Assert.Throws<ArgumentOutOfRangeException>(() => scenario.ExecuteAsync());
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [Test]
    public void Execute_Cancelled_DoesNotOpenTransaction()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => scenario.ExecuteAsync(cancellationToken: cancellation.Token));
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [Test]
    public void Execute_CancelledAfterSelection_LeavesDeliveryAvailable()
    {
        using var cancellation = new CancellationTokenSource();
        storage.Entries.Add(Entry());
        storage.AfterSelection = cancellation.Cancel;
        Assert.ThrowsAsync<OperationCanceledException>(() =>
            scenario.ExecuteAsync(cancellationToken: cancellation.Token));
        Assert.That(storage.Entries.Single().Delivery.Status, Is.EqualTo(DeliveryStatus.Pending));
    }

    [Test]
    public void Execute_CommitFails_DoesNotReturnOrPersistClaims()
    {
        storage.Entries.AddRange([Entry(), Entry()]);
        storage.CommitFailure = new InvalidOperationException("Commit failed");
        var error = Assert.ThrowsAsync<InvalidOperationException>(() => scenario.ExecuteAsync(2));
        Assert.That(error, Is.SameAs(storage.CommitFailure));
        Assert.That(storage.Committed, Is.False);
        Assert.That(storage.Entries.All(x => x.Delivery.Status == DeliveryStatus.Pending
                                             && x.Delivery.ClaimToken is null && x.Delivery.AttemptCount == 0),
            Is.True);
    }

    private static DeliveryForClaim Entry(DateTimeOffset? scheduledAt = null, DateTimeOffset? createdAt = null)
    {
        var creation = createdAt ?? CreatedAt.AddMinutes(10);
        var occurrence = new ReminderOccurrence(Guid.NewGuid(), Guid.NewGuid(), scheduledAt ?? CreatedAt,
            "Снимок названия", " Текст\nсообщения ", creation);
        var delivery = new Delivery(Guid.NewGuid(), occurrence.Id, Guid.NewGuid(), ChannelType.Telegram,
            "{\"chatId\":\"-1001234567890\"}", creation);
        return new DeliveryForClaim(delivery, occurrence);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = ClaimDeliveriesTests.Now;

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    private sealed class Storage : IDeliveryRepository, ITransactionRunner
    {
        private List<DeliveryForClaim>? working;
        public List<DeliveryForClaim> Entries { get; private set; } = [];
        public bool Committed { get; private set; }
        public int TransactionCount { get; private set; }
        public Exception? CommitFailure { get; set; }
        public Action? AfterSelection { get; set; }

        public Task<DeliveryForManagement?> GetForTeamUpdateAsync(
            Guid teamId, Guid deliveryId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<Delivery?> GetForUpdateAsync(Guid deliveryId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<DeliveryForClaim>> ListReadyForUpdateAsync(
            DateTimeOffset readyAt, int maxCount, CancellationToken cancellationToken)
        {
            Assert.That(working, Is.Not.Null);
            IReadOnlyList<DeliveryForClaim> selected = working!
                .Where(x => (x.Delivery.Status is DeliveryStatus.Pending or DeliveryStatus.RetryScheduled
                             && x.Delivery.NextAttemptAt <= readyAt)
                            || (x.Delivery.Status == DeliveryStatus.Processing && x.Delivery.LeaseUntil <= readyAt))
                .OrderBy(x => x.Occurrence.ScheduledAt).ThenBy(x => x.Delivery.Id).Take(maxCount).ToArray();
            AfterSelection?.Invoke();
            return Task.FromResult(selected);
        }

        public Task AddAsync(Delivery delivery, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
        {
            Assert.That(working, Is.Null);
            TransactionCount++;
            Committed = false;
            // Отдельные экземпляры имитируют отслеживание в контексте одной транзакции.
            working = Entries.Select(x => x with { Delivery = Copy(x.Delivery) }).ToList();
            try
            {
                var result = await action(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (CommitFailure is not null)
                    throw CommitFailure;
                Entries = working;
                Committed = true;
                return result;
            }
            finally
            {
                working = null;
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

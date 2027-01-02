using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Application.Scheduling;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Scheduling;

namespace ReminderService.UnitTests.ApplicationTests.SchedulingTests;

public class ProcessDueRemindersTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = CreatedAt.AddDays(3).AddHours(12);
    private readonly Guid teamId = Guid.NewGuid();
    private Clock clock = null!;
    private ProcessDueReminders scenario = null!;
    private Storage storage = null!;

    [SetUp]
    public void SetUp()
    {
        storage = new Storage();
        clock = new Clock();
        scenario = new ProcessDueReminders(storage, storage, storage, storage, storage, clock);
    }

    [Test]
    public async Task Execute_NoDueReminders_ReturnsZero()
    {
        Assert.That(await scenario.ExecuteAsync(), Is.Zero);
        Assert.That(storage.Occurrences, Is.Empty);
    }

    [Test]
    public async Task Execute_OneTimeReminder_CreatesSnapshotsAndCompletesSchedule()
    {
        var reminder = Reminder();
        var scheduledAt = reminder.NextOccurrenceAt;
        storage.Reminders.Add(reminder);
        var firstChannel = Channel();
        var secondChannel = Channel();
        storage.Channels.AddRange([firstChannel, secondChannel]);

        Assert.That(await scenario.ExecuteAsync(), Is.EqualTo(1));
        var occurrence = storage.Occurrences.Single();
        Assert.Multiple(() =>
        {
            Assert.That(occurrence.Id, Is.Not.EqualTo(Guid.Empty));
            Assert.That(occurrence.ReminderId, Is.EqualTo(reminder.Id));
            Assert.That(occurrence.ScheduledAt, Is.EqualTo(scheduledAt));
            Assert.That(occurrence.CreatedAt, Is.EqualTo(Now));
            Assert.That(occurrence.TitleSnapshot, Is.EqualTo(reminder.Title));
            Assert.That(occurrence.TextSnapshot, Is.EqualTo(reminder.Text));
            Assert.That(storage.Deliveries, Has.Count.EqualTo(2));
            Assert.That(storage.Deliveries.Select(x => x.ChannelId),
                Is.EquivalentTo(new[] { firstChannel.Id, secondChannel.Id }));
            Assert.That(storage.Deliveries.Select(x => x.Id).Distinct().Count(), Is.EqualTo(2));
            Assert.That(storage.Deliveries.All(x => x.OccurrenceId == occurrence.Id
                                                    && x.Status == DeliveryStatus.Pending && x.AttemptCount == 0
                                                    && x.NextAttemptAt == Now && x.CreatedAt == Now), Is.True);
            Assert.That(storage.Deliveries.Single(x => x.ChannelId == firstChannel.Id).DestinationSnapshot,
                Is.EqualTo(firstChannel.Settings));
            Assert.That(storage.Deliveries.Single(x => x.ChannelId == firstChannel.Id).ChannelTypeSnapshot,
                Is.EqualTo(firstChannel.Type));
            Assert.That(reminder.Status, Is.EqualTo(ReminderStatus.Completed));
            Assert.That(reminder.NextOccurrenceAt, Is.Null);
            Assert.That(reminder.Version, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Execute_MissedRepeats_CreatesEveryDueOccurrenceInSeparateTransaction()
    {
        var reminder = Reminder(RepeatUnit.Day);
        storage.Reminders.Add(reminder);
        storage.Channels.Add(Channel());

        Assert.That(await scenario.ExecuteAsync(), Is.EqualTo(3));
        Assert.Multiple(() =>
        {
            Assert.That(storage.Occurrences.Select(x => x.ScheduledAt), Is.EqualTo(new[]
            {
                CreatedAt.AddDays(1), CreatedAt.AddDays(2), CreatedAt.AddDays(3)
            }));
            Assert.That(reminder.NextOccurrenceAt, Is.EqualTo(CreatedAt.AddDays(4)));
            Assert.That(reminder.Version, Is.EqualTo(4));
            Assert.That(storage.Deliveries, Has.Count.EqualTo(3));
            Assert.That(storage.CommittedOccurrenceCounts, Is.EqualTo(new[] { 1, 1, 1, 0 }));
        });
    }

    [Test]
    public async Task Execute_NoActiveChannels_SavesOccurrenceAndAdvancesSchedule()
    {
        var reminder = Reminder();
        storage.Reminders.Add(reminder);
        var disabled = Channel();
        disabled.Disable();
        var deleted = Channel();
        deleted.Delete(Now);
        storage.Channels.AddRange([disabled, deleted, Channel(Guid.NewGuid())]);

        Assert.That(await scenario.ExecuteAsync(), Is.EqualTo(1));
        Assert.That(storage.Occurrences, Has.Count.EqualTo(1));
        Assert.That(storage.Deliveries, Is.Empty);
        Assert.That(reminder.Status, Is.EqualTo(ReminderStatus.Completed));
    }

    [Test]
    public async Task Execute_FuturePausedDeletedAndCompletedReminders_AreSkipped()
    {
        var future = Reminder(startDate: new DateOnly(2026, 12, 10));
        var paused = Reminder();
        paused.Pause(CreatedAt);
        var deleted = Reminder();
        deleted.Delete(CreatedAt);
        var completed = Reminder();
        completed.AdvanceSchedule(Now);
        storage.Reminders.AddRange([future, paused, deleted, completed]);
        Assert.That(await scenario.ExecuteAsync(), Is.Zero);
        Assert.That(storage.Occurrences, Is.Empty);
    }

    [Test]
    public async Task Execute_DueExactlyAtBoundary_IsProcessed()
    {
        clock.Now = CreatedAt.AddDays(1);
        storage.Reminders.Add(Reminder());
        Assert.That(await scenario.ExecuteAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task Execute_DefaultBatchLimit_LeavesRemainingWorkForNextCall()
    {
        storage.Reminders.AddRange(Enumerable.Range(0, 101).Select(_ => Reminder()));
        Assert.That(await scenario.ExecuteAsync(), Is.EqualTo(100));
        Assert.That(storage.Occurrences, Has.Count.EqualTo(100));
        Assert.That(await scenario.ExecuteAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task Execute_BatchLimit_CanContinueMissedScheduleOnNextCall()
    {
        storage.Reminders.Add(Reminder(RepeatUnit.Day));
        Assert.That(await scenario.ExecuteAsync(2), Is.EqualTo(2));
        Assert.That(await scenario.ExecuteAsync(2), Is.EqualTo(1));
        Assert.That(storage.Occurrences.Select(x => x.ScheduledAt).Distinct().Count(), Is.EqualTo(3));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(101)]
    public void Execute_InvalidLimit_DoesNotOpenTransaction(int maxCount)
    {
        Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => scenario.ExecuteAsync(maxCount));
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [Test]
    public void Execute_Cancelled_DoesNotOpenTransaction()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.ThrowsAsync<OperationCanceledException>(() =>
            scenario.ExecuteAsync(cancellationToken: cancellation.Token));
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [Test]
    public void Execute_FailureDuringDeliveries_AbortsTransactionAndPreservesSchedule()
    {
        var reminder = Reminder();
        storage.Reminders.Add(reminder);
        storage.Channels.AddRange([Channel(), Channel()]);
        storage.FailOnDeliveryNumber = 2;
        var error = Assert.ThrowsAsync<InvalidOperationException>(() => scenario.ExecuteAsync());
        Assert.Multiple(() =>
        {
            Assert.That(error, Is.SameAs(storage.Failure));
            Assert.That(storage.Occurrences, Is.Empty);
            Assert.That(storage.Deliveries, Is.Empty);
            Assert.That(storage.AbortedTransactions, Is.EqualTo(1));
            Assert.That(reminder.NextOccurrenceAt, Is.EqualTo(CreatedAt.AddDays(1)));
            Assert.That(reminder.Version, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Execute_ClockAdvancesDuringBatch_KeepsInitialDueBoundary()
    {
        clock.Now = CreatedAt.AddDays(1);
        clock.AdvanceAfterRead = TimeSpan.FromDays(1);
        storage.Reminders.Add(Reminder(RepeatUnit.Day));
        Assert.That(await scenario.ExecuteAsync(), Is.EqualTo(1));
        Assert.That(storage.Occurrences.Single().ScheduledAt, Is.EqualTo(CreatedAt.AddDays(1)));
    }

    private Reminder Reminder(RepeatUnit unit = RepeatUnit.None, DateOnly? startDate = null)
    {
        return new Reminder(Guid.NewGuid(), teamId, "Название", " Текст\nсообщения ",
            new ReminderSchedule(startDate ?? new DateOnly(2026, 12, 2), TimeOnly.MinValue, "Etc/UTC", unit,
                unit == RepeatUnit.None ? null : 1, null), Guid.NewGuid(), CreatedAt);
    }

    private DeliveryChannel Channel(Guid? channelTeamId = null)
    {
        return new DeliveryChannel(
            Guid.NewGuid(), channelTeamId ?? teamId, "Чат", ChannelType.Telegram,
            "{\"chatId\":\"-1001234567890\"}", CreatedAt);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = ProcessDueRemindersTests.Now;
        public TimeSpan AdvanceAfterRead { get; set; }

        public override DateTimeOffset GetUtcNow()
        {
            var now = Now;
            Now += AdvanceAfterRead;
            return now;
        }
    }

    private sealed class Storage : IReminderRepository, IDeliveryChannelRepository,
        IOccurrenceRepository, IDeliveryRepository, ITransactionRunner
    {
        private readonly List<Delivery> pendingDeliveries = [];
        private readonly List<ReminderOccurrence> pendingOccurrences = [];
        private bool transactionActive;
        public List<Reminder> Reminders { get; } = [];
        public List<DeliveryChannel> Channels { get; } = [];
        public List<ReminderOccurrence> Occurrences { get; } = [];
        public List<Delivery> Deliveries { get; } = [];
        public List<int> CommittedOccurrenceCounts { get; } = [];
        public int TransactionCount { get; private set; }
        public int AbortedTransactions { get; private set; }
        public int FailOnDeliveryNumber { get; set; }
        public Exception Failure { get; } = new InvalidOperationException("Storage failed");

        Task<DeliveryChannel?> IDeliveryChannelRepository.GetForTeamUpdateAsync(
            Guid teamId, Guid channelId, CancellationToken cancellationToken, bool includeDeleted)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<DeliveryChannel>> ListActiveAsync(Guid teamId, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.True);
            IReadOnlyList<DeliveryChannel> channels = Channels
                .Where(x => x.TeamId == teamId && x.IsEnabled && x.DeletedAt is null).ToArray();
            return Task.FromResult(channels);
        }

        public Task AddAsync(DeliveryChannel channel, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<DeliveryChannel>> ListForTeamAsync(Guid teamId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<DeliveryChannel?> GetForTeamAsync(Guid teamId, Guid channelId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<bool> HasActiveAsync(Guid teamId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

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
            throw new NotSupportedException();
        }

        public Task AddAsync(Delivery delivery, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.True);
            if (pendingDeliveries.Count + 1 == FailOnDeliveryNumber)
                throw Failure;
            pendingDeliveries.Add(delivery);
            return Task.CompletedTask;
        }

        public Task AddAsync(ReminderOccurrence occurrence, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.True);
            pendingOccurrences.Add(occurrence);
            return Task.CompletedTask;
        }

        Task<Reminder?> IReminderRepository.GetForTeamUpdateAsync(
            Guid teamId, Guid reminderId, CancellationToken cancellationToken, bool includeDeleted)
        {
            throw new NotSupportedException();
        }

        public Task<Reminder?> GetNextDueForUpdateAsync(DateTimeOffset dueAt, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.True);
            return Task.FromResult(Reminders
                .Where(x => x.Status == ReminderStatus.Active && x.NextOccurrenceAt <= dueAt)
                .OrderBy(x => x.NextOccurrenceAt).ThenBy(x => x.Id).FirstOrDefault());
        }

        public Task AddAsync(Reminder reminder, CancellationToken cancellationToken)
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
                Occurrences.AddRange(pendingOccurrences);
                Deliveries.AddRange(pendingDeliveries);
                CommittedOccurrenceCounts.Add(pendingOccurrences.Count);
                return result;
            }
            catch
            {
                AbortedTransactions++;
                throw;
            }
            finally
            {
                pendingOccurrences.Clear();
                pendingDeliveries.Clear();
                transactionActive = false;
            }
        }
    }
}

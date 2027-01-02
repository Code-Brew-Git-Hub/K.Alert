using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Application.Errors;
using ReminderService.Application.Reminders;
using ReminderService.Application.Teams;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;
using ReminderService.Domain.Scheduling;

namespace ReminderService.UnitTests.ApplicationTests.RemindersTests;

public class ReminderStateTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = CreatedAt.AddDays(2);
    private readonly Guid teamId = Guid.NewGuid();
    private readonly Guid userId = Guid.NewGuid();
    private Clock clock = null!;
    private DeleteReminder delete = null!;
    private PauseReminder pause = null!;
    private ResumeReminder resume = null!;
    private Storage storage = null!;

    [SetUp]
    public void SetUp()
    {
        storage = new Storage { Saved = Reminder() };
        clock = new Clock();
        var access = new TeamAccessService(storage, storage);
        pause = new PauseReminder(storage, access, storage, clock);
        resume = new ResumeReminder(storage, storage, access, storage, clock);
        delete = new DeleteReminder(storage, access, storage, clock);
    }

    [Test]
    public async Task Pause_OverdueActiveReminder_ClearsNextTimeAndPreservesSchedule()
    {
        storage.HasActiveChannel = false;
        var before = ReminderDetails.From(storage.Saved!);
        var result = await pause.ExecuteAsync(Command(), userId);
        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(ReminderStatus.Paused));
            Assert.That(result.NextOccurrenceAt, Is.Null);
            Assert.That(result.Version, Is.EqualTo(before.Version + 1));
            Assert.That(result.UpdatedAt, Is.EqualTo(Now));
            Assert.That(result.StartLocalDate, Is.EqualTo(before.StartLocalDate));
            Assert.That(result.LocalTime, Is.EqualTo(before.LocalTime));
            Assert.That(result.RepeatUnit, Is.EqualTo(before.RepeatUnit));
            Assert.That(result.RepeatInterval, Is.EqualTo(before.RepeatInterval));
            Assert.That(result.CreatedByUserId, Is.EqualTo(before.CreatedByUserId));
            Assert.That(storage.ChannelChecked, Is.False);
        });
    }

    [Test]
    public async Task Pause_AlreadyPaused_PreservesVersionAndTimestamp()
    {
        storage.Saved!.Pause(CreatedAt);
        var before = ReminderDetails.From(storage.Saved);
        Assert.That(await pause.ExecuteAsync(Command(), userId), Is.EqualTo(before));
    }

    [Test]
    public async Task Resume_PausedRepeatingReminder_SkipsMissedDates()
    {
        storage.Saved!.Pause(CreatedAt);
        var command = Command();
        var result = await resume.ExecuteAsync(command, userId);
        Assert.That(result.Status, Is.EqualTo(ReminderStatus.Active));
        Assert.That(result.NextOccurrenceAt, Is.EqualTo(new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero)));
        Assert.That(result.StartLocalDate, Is.EqualTo(new DateOnly(2026, 12, 5)));
        Assert.That(result.Version, Is.EqualTo(command.Version + 1));
        Assert.That(storage.ChannelChecked, Is.True);
    }

    [Test]
    public async Task Resume_ExactlyAtOccurrence_ChoosesStrictlyFutureDate()
    {
        storage.Saved!.Pause(CreatedAt);
        clock.Now = new DateTimeOffset(2026, 12, 6, 0, 0, 0, TimeSpan.Zero);
        var result = await resume.ExecuteAsync(Command(), userId);
        Assert.That(result.NextOccurrenceAt, Is.EqualTo(clock.Now.AddDays(1)));
    }

    [Test]
    public async Task Resume_AlreadyActive_DoesNotRecalculateOrRequireChannel()
    {
        storage.HasActiveChannel = false;
        var before = ReminderDetails.From(storage.Saved!);
        Assert.That(await resume.ExecuteAsync(Command(), userId), Is.EqualTo(before));
        Assert.That(storage.ChannelChecked, Is.False);
    }

    [Test]
    public void Resume_NoFutureOccurrences_PreservesPausedState()
    {
        storage.Saved = Reminder(repeating: false);
        storage.Saved.Pause(CreatedAt);
        var before = ReminderDetails.From(storage.Saved);
        var error = Assert.ThrowsAsync<DomainRuleException>(() => resume.ExecuteAsync(Command(), userId));
        Assert.That(error!.Error, Is.EqualTo(DomainError.NoFutureOccurrences));
        Assert.That(ReminderDetails.From(storage.Saved), Is.EqualTo(before));
    }

    [Test]
    public void Resume_NoActiveChannels_RollsBackTransition()
    {
        storage.Saved!.Pause(CreatedAt);
        storage.HasActiveChannel = false;
        var before = ReminderDetails.From(storage.Saved);
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => resume.ExecuteAsync(Command(), userId));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.NoActiveChannels));
        Assert.That(ReminderDetails.From(storage.Saved), Is.EqualTo(before));
    }

    [TestCase("pause")]
    [TestCase("resume")]
    public void CompletedReminder_RejectsPauseAndResume(string action)
    {
        storage.Saved = Reminder(ReminderStatus.Completed);
        var error = Assert.ThrowsAsync<DomainRuleException>(() => Invoke(action));
        Assert.That(error!.Error, Is.EqualTo(DomainError.InvalidReminderState));
    }

    [TestCase(ReminderStatus.Active)]
    [TestCase(ReminderStatus.Paused)]
    [TestCase(ReminderStatus.Completed)]
    public async Task Delete_VisibleState_IsLogicallyDeleted(ReminderStatus status)
    {
        storage.Saved = Reminder(status);
        storage.HasActiveChannel = false;
        var before = ReminderDetails.From(storage.Saved);
        await delete.ExecuteAsync(Command(), userId);
        Assert.That(storage.Saved.Status, Is.EqualTo(ReminderStatus.Deleted));
        Assert.That(storage.Saved.NextOccurrenceAt, Is.Null);
        Assert.That(storage.Saved.Version, Is.EqualTo(before.Version + 1));
        Assert.That(storage.Saved.UpdatedAt, Is.EqualTo(Now));
        Assert.That(storage.Saved.Text, Is.EqualTo(before.Text));
        Assert.That(storage.ChannelChecked, Is.False);
    }

    [Test]
    public async Task Delete_RepeatedWithStalePositiveVersion_PreservesOriginalDeletion()
    {
        var originalCommand = Command();
        await delete.ExecuteAsync(originalCommand, userId);
        var before = ReminderDetails.From(storage.Saved!);
        clock.Now = Now.AddDays(1);
        await delete.ExecuteAsync(originalCommand, userId);
        Assert.That(ReminderDetails.From(storage.Saved!), Is.EqualTo(before));
    }

    [TestCase("pause", ReminderStatus.Paused)]
    [TestCase("resume", ReminderStatus.Active)]
    [TestCase("pause", ReminderStatus.Completed)]
    [TestCase("resume", ReminderStatus.Completed)]
    [TestCase("delete", ReminderStatus.Active)]
    public void StaleVersion_IsCheckedBeforeState(string action, ReminderStatus status)
    {
        storage.Saved = Reminder(status);
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() =>
            Invoke(action, Command() with { Version = storage.Saved.Version + 1 }));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.VersionConflict));
        Assert.That(storage.ChannelChecked, Is.False);
    }

    [TestCase("pause")]
    [TestCase("resume")]
    public void DeletedReminder_IsNotFound(string action)
    {
        storage.Saved!.Delete(Now);
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => Invoke(action));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.ReminderNotFound));
    }

    [TestCase("pause", true)]
    [TestCase("resume", true)]
    [TestCase("delete", true)]
    [TestCase("pause", false)]
    [TestCase("resume", false)]
    [TestCase("delete", false)]
    public void MissingOrOtherTeamReminder_IsNotFound(string action, bool missing)
    {
        var command = Command();
        if (missing)
            storage.Saved = null;
        else
            command = command with { TeamId = Guid.NewGuid() };
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => Invoke(action, command));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.ReminderNotFound));
    }

    [TestCase("pause")]
    [TestCase("resume")]
    [TestCase("delete")]
    public void NonMember_IsRejectedBeforeReadingReminder(string action)
    {
        storage.IsMember = false;
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => Invoke(action));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.TeamNotFound));
        Assert.That(storage.ReminderRead, Is.False);
    }

    [TestCase("teamId")]
    [TestCase("reminderId")]
    [TestCase("version")]
    public void InvalidParameters_AreValidatedForAllActions(string field)
    {
        storage.Saved!.Delete(Now);
        var command = field switch
        {
            "teamId" => Command() with { TeamId = Guid.Empty },
            "reminderId" => Command() with { ReminderId = Guid.Empty },
            _ => Command() with { Version = 0 }
        };
        foreach (var action in new[] { "pause", "resume", "delete" })
        {
            var error = Assert.Throws<ApplicationValidationException>(() => { _ = Invoke(action, command); });
            Assert.That(error!.Errors.ContainsKey(field), Is.True);
        }

        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [TestCase("pause")]
    [TestCase("resume")]
    [TestCase("delete")]
    public void CommitFailure_DoesNotPersistTransition(string action)
    {
        if (action == "resume")
            storage.Saved!.Pause(CreatedAt);
        storage.CommitFailure = new InvalidOperationException("Commit failed");
        var before = ReminderDetails.From(storage.Saved!);
        var error = Assert.ThrowsAsync<InvalidOperationException>(() => Invoke(action));
        Assert.That(error, Is.SameAs(storage.CommitFailure));
        Assert.That(ReminderDetails.From(storage.Saved!), Is.EqualTo(before));
    }

    [TestCase("pause")]
    [TestCase("resume")]
    [TestCase("delete")]
    public void CancelledRequest_DoesNotOpenTransaction(string action)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => { _ = Invoke(action, token: cancellation.Token); });
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    private Task Invoke(string action, ReminderStateCommand? command = null, CancellationToken token = default)
    {
        return action switch
        {
            "pause" => pause.ExecuteAsync(command ?? Command(), userId, token),
            "resume" => resume.ExecuteAsync(command ?? Command(), userId, token),
            "delete" => delete.ExecuteAsync(command ?? Command(), userId, token),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
    }

    private ReminderStateCommand Command()
    {
        return new ReminderStateCommand(teamId, storage.Saved!.Id, storage.Saved.Version);
    }

    private Reminder Reminder(ReminderStatus status = ReminderStatus.Active, bool repeating = true)
    {
        var reminder = new Reminder(Guid.NewGuid(), teamId, "Название", "Текст",
            new ReminderSchedule(new DateOnly(2026, 12, 5), TimeOnly.MinValue, "Etc/UTC",
                repeating ? RepeatUnit.Day : RepeatUnit.None, repeating ? 1 : null, null), Guid.NewGuid(), CreatedAt);
        if (status == ReminderStatus.Paused)
            reminder.Pause(CreatedAt);
        if (status == ReminderStatus.Completed)
        {
            reminder = Reminder(repeating: false);
            reminder.AdvanceSchedule(reminder.NextOccurrenceAt!.Value);
        }

        return reminder;
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = ReminderStateTests.Now;

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    private sealed class Storage : IReminderRepository, IDeliveryChannelRepository,
        ITeamRepository, ITeamMemberRepository, ITransactionRunner
    {
        private Guid lockedTeam;
        private bool teamLocked;
        private bool transactionActive;
        private Reminder? working;

        public Reminder? Saved { get; set; }
        public bool IsMember { get; set; } = true;
        public bool HasActiveChannel { get; set; } = true;
        public bool ChannelChecked { get; private set; }
        public bool ReminderRead { get; private set; }
        public int TransactionCount { get; private set; }
        public Exception? CommitFailure { get; set; }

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
            Assert.That(transactionActive && teamLocked && ReminderRead, Is.True);
            Assert.That(teamId, Is.EqualTo(lockedTeam));
            ChannelChecked = true;
            return Task.FromResult(HasActiveChannel);
        }

        Task<DeliveryChannel?> IDeliveryChannelRepository.GetForTeamUpdateAsync(
            Guid teamId, Guid channelId, CancellationToken cancellationToken, bool includeDeleted)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<DeliveryChannel>> ListActiveAsync(Guid teamId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<Reminder?> GetForTeamUpdateAsync(Guid teamId, Guid reminderId, CancellationToken cancellationToken,
            bool includeDeleted)
        {
            Assert.That(transactionActive && teamLocked && IsMember, Is.True);
            Assert.That(teamId, Is.EqualTo(lockedTeam));
            ReminderRead = true;
            return Task.FromResult(working?.TeamId == teamId && working.Id == reminderId
                                                             && (includeDeleted ||
                                                                 working.Status != ReminderStatus.Deleted)
                ? working
                : null);
        }

        public Task AddAsync(Reminder reminder, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<Reminder?> GetNextDueForUpdateAsync(DateTimeOffset dueAt, CancellationToken cancellationToken)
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

        public Task<bool> IsMemberAsync(Guid id, Guid userId, CancellationToken cancellationToken)
        {
            Assert.That(teamLocked, Is.True);
            Assert.That(id, Is.EqualTo(lockedTeam));
            return Task.FromResult(IsMember);
        }

        public Task AddAsync(Team entity, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<bool> LockAsync(Guid id, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.True);
            teamLocked = true;
            lockedTeam = id;
            return Task.FromResult(true);
        }

        public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.False);
            transactionActive = true;
            TransactionCount++;
            working = Saved is null ? null : Copy(Saved);
            try
            {
                var result = await action(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (CommitFailure is not null)
                    throw CommitFailure;
                Saved = working;
                return result;
            }
            finally
            {
                transactionActive = false;
                teamLocked = false;
                working = null;
            }
        }

        private static Reminder Copy(Reminder source)
        {
            var copy = new Reminder(source.Id, source.TeamId, source.Title, source.Text,
                new ReminderSchedule(source.StartLocalDate, source.LocalTime, source.TimeZoneId, source.RepeatUnit,
                    source.RepeatInterval, source.EndLocalDate), source.CreatedByUserId, source.CreatedAt);
            foreach (var property in typeof(Reminder).GetProperties().Where(x => x.CanWrite))
                property.SetValue(copy, property.GetValue(source));
            return copy;
        }
    }
}

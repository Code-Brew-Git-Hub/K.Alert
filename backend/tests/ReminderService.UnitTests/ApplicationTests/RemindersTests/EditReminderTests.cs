using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Application.Common;
using ReminderService.Application.Errors;
using ReminderService.Application.Reminders;
using ReminderService.Application.Teams;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Scheduling;

namespace ReminderService.UnitTests.ApplicationTests.RemindersTests;

public class EditReminderTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = CreatedAt.AddDays(2);
    private readonly Guid teamId = Guid.NewGuid();
    private readonly Guid userId = Guid.NewGuid();
    private UpdateReminderContent content = null!;
    private ChangeReminderSchedule schedule = null!;
    private Storage storage = null!;

    [SetUp]
    public void SetUp()
    {
        storage = new Storage { Saved = Reminder() };
        var access = new TeamAccessService(storage, storage);
        content = new UpdateReminderContent(storage, access, storage, new Clock());
        schedule = new ChangeReminderSchedule(storage, storage, access, storage, new Clock());
    }

    [TestCase(ReminderStatus.Active)]
    [TestCase(ReminderStatus.Paused)]
    [TestCase(ReminderStatus.Completed)]
    public async Task Content_ChangesTextAndTitleWithoutChangingScheduleOrAuthor(ReminderStatus status)
    {
        storage.Saved = Reminder(status);
        storage.HasActiveChannel = false;
        var before = ReminderDetails.From(storage.Saved);
        var command = ContentCommand() with { Text = new OptionalField<string>(" Текст\nс пробелами ") };
        var result = await content.ExecuteAsync(command, userId);
        Assert.Multiple(() =>
        {
            Assert.That(result.Title, Is.EqualTo("Новое название"));
            Assert.That(result.Text, Is.EqualTo(" Текст\nс пробелами "));
            Assert.That(result.Status, Is.EqualTo(status));
            Assert.That(result.NextOccurrenceAt, Is.EqualTo(before.NextOccurrenceAt));
            Assert.That(result.CreatedByUserId, Is.EqualTo(before.CreatedByUserId));
            Assert.That(result.StartLocalDate, Is.EqualTo(before.StartLocalDate));
            Assert.That(result.Version, Is.EqualTo(before.Version + 1));
            Assert.That(result.UpdatedAt, Is.EqualTo(Now));
            Assert.That(storage.ChannelChecked, Is.False);
        });
    }

    [Test]
    public async Task Content_AbsentFieldIsPreserved()
    {
        var title = storage.Saved!.Title;
        var result = await content.ExecuteAsync(new UpdateReminderContentCommand(teamId, storage.Saved.Id,
            storage.Saved.Version, Text: new OptionalField<string>("Другой текст")), userId);
        Assert.That(result.Title, Is.EqualTo(title));
        Assert.That(result.Text, Is.EqualTo("Другой текст"));
    }

    [Test]
    public async Task Content_IdenticalAfterTrim_PreservesVersionAndTimestamp()
    {
        var before = ReminderDetails.From(storage.Saved!);
        var result = await content.ExecuteAsync(ContentCommand() with
        {
            Title = new OptionalField<string>(" " + before.Title + " ")
        }, userId);
        Assert.That(result, Is.EqualTo(before));
    }

    [TestCase("missingFields")]
    [TestCase("nullTitle")]
    [TestCase("nullText")]
    [TestCase("title")]
    [TestCase("text")]
    [TestCase("version")]
    public void Content_InvalidCommand_DoesNotSave(string invalid)
    {
        var command = invalid switch
        {
            "missingFields" => ContentCommand() with { Title = default },
            "nullTitle" => ContentCommand() with { Title = new OptionalField<string>(null) },
            "nullText" => ContentCommand() with { Text = new OptionalField<string>(null) },
            "title" => ContentCommand() with { Title = new OptionalField<string>("Перенос\nстроки") },
            "text" => ContentCommand() with { Text = new OptionalField<string>(new string('a', 3801)) },
            _ => ContentCommand() with { Version = 0 }
        };
        var before = ReminderDetails.From(storage.Saved!);
        var error = Assert.ThrowsAsync<ApplicationValidationException>(async () =>
            await content.ExecuteAsync(command, userId));
        var field = invalid switch { "missingFields" or "nullTitle" => "title", "nullText" => "text", _ => invalid };
        Assert.That(error!.Errors.ContainsKey(field), Is.True);
        Assert.That(ReminderDetails.From(storage.Saved!), Is.EqualTo(before));
    }

    [TestCase(ReminderStatus.Active)]
    [TestCase(ReminderStatus.Paused)]
    [TestCase(ReminderStatus.Completed)]
    public async Task Schedule_NewFutureSchedule_UsesExpectedState(ReminderStatus status)
    {
        storage.Saved = Reminder(status);
        var before = ReminderDetails.From(storage.Saved);
        storage.HasActiveChannel = status != ReminderStatus.Paused;
        var result = await schedule.ExecuteAsync(ScheduleCommand(), userId);
        Assert.Multiple(() =>
        {
            Assert.That(result.StartLocalDate, Is.EqualTo(new DateOnly(2026, 12, 7)));
            Assert.That(result.Status,
                Is.EqualTo(status == ReminderStatus.Paused ? ReminderStatus.Paused : ReminderStatus.Active));
            Assert.That(result.NextOccurrenceAt, Is.EqualTo(status == ReminderStatus.Paused
                ? null
                : new DateTimeOffset(2026, 12, 7, 4, 0, 0, TimeSpan.Zero)));
            Assert.That(result.Title, Is.EqualTo(before.Title));
            Assert.That(result.Text, Is.EqualTo(before.Text));
            Assert.That(result.CreatedByUserId, Is.EqualTo(before.CreatedByUserId));
            Assert.That(result.Version, Is.EqualTo(before.Version + 1));
            Assert.That(result.UpdatedAt, Is.EqualTo(Now));
            Assert.That(storage.ChannelChecked, Is.EqualTo(status != ReminderStatus.Paused));
        });
    }

    [TestCase(ReminderStatus.Active)]
    [TestCase(ReminderStatus.Paused)]
    [TestCase(ReminderStatus.Completed)]
    public async Task Schedule_UnchangedPastSchedule_SkipsFutureAndChannelChecks(ReminderStatus status)
    {
        storage.Saved = Reminder(status);
        storage.HasActiveChannel = false;
        var before = ReminderDetails.From(storage.Saved);
        var command = ScheduleCommand() with { StartLocalDate = before.StartLocalDate };
        var result = await schedule.ExecuteAsync(command, userId);
        Assert.That(result, Is.EqualTo(before));
        Assert.That(storage.ChannelChecked, Is.False);
    }

    [TestCase(ReminderStatus.Active)]
    [TestCase(ReminderStatus.Completed)]
    public void Schedule_NoChannels_RollsBackScheduleAndStatus(ReminderStatus status)
    {
        storage.Saved = Reminder(status);
        storage.HasActiveChannel = false;
        var before = ReminderDetails.From(storage.Saved);
        var error =
            Assert.ThrowsAsync<ApplicationErrorException>(() => schedule.ExecuteAsync(ScheduleCommand(), userId));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.NoActiveChannels));
        Assert.That(ReminderDetails.From(storage.Saved), Is.EqualTo(before));
    }

    [TestCase("startLocalDate")]
    [TestCase("timeZoneId")]
    [TestCase("repeatUnit")]
    [TestCase("repeatInterval")]
    [TestCase("endLocalDate")]
    public void Schedule_InvalidFields_DoNotSave(string field)
    {
        var command = field switch
        {
            "startLocalDate" => ScheduleCommand() with
            {
                StartLocalDate = new DateOnly(2026, 12, 6), LocalTime = new TimeOnly(15, 0)
            },
            "timeZoneId" => ScheduleCommand() with { TimeZoneId = "Invalid/Zone" },
            "repeatUnit" => ScheduleCommand() with { RepeatUnit = (RepeatUnit)999 },
            "repeatInterval" => ScheduleCommand() with { RepeatUnit = RepeatUnit.Day, RepeatInterval = 0 },
            _ => ScheduleCommand() with { EndLocalDate = new DateOnly(2026, 12, 1) }
        };
        var before = ReminderDetails.From(storage.Saved!);
        var error = Assert.ThrowsAsync<ApplicationValidationException>(() => schedule.ExecuteAsync(command, userId));
        Assert.That(error!.Errors.ContainsKey(field), Is.True);
        Assert.That(ReminderDetails.From(storage.Saved!), Is.EqualTo(before));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Edit_StaleVersion_ConflictsEvenWithoutActualChanges(bool editingContent)
    {
        var reminder = storage.Saved!;
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => editingContent
            ? (Task)content.ExecuteAsync(ContentCommand() with
            {
                Title = new OptionalField<string>(reminder.Title), Version = reminder.Version + 1
            }, userId)
            : schedule.ExecuteAsync(ScheduleCommand() with
            {
                StartLocalDate = reminder.StartLocalDate, Version = reminder.Version + 1
            }, userId));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.VersionConflict));
        Assert.That(storage.ChannelChecked, Is.False);
    }

    [TestCase(true, "missing")]
    [TestCase(false, "missing")]
    [TestCase(true, "deleted")]
    [TestCase(false, "deleted")]
    [TestCase(true, "otherTeam")]
    [TestCase(false, "otherTeam")]
    public void Edit_UnavailableReminder_ReportsNotFound(bool editingContent, string reason)
    {
        var contentCommand = ContentCommand();
        var scheduleCommand = ScheduleCommand();
        if (reason == "missing")
        {
            storage.Saved = null;
        }
        else if (reason == "deleted")
        {
            storage.Saved!.Delete(Now);
        }
        else
        {
            contentCommand = contentCommand with { TeamId = Guid.NewGuid() };
            scheduleCommand = scheduleCommand with { TeamId = contentCommand.TeamId };
        }

        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => editingContent
            ? (Task)content.ExecuteAsync(contentCommand, userId)
            : schedule.ExecuteAsync(scheduleCommand, userId));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.ReminderNotFound));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Edit_NonMember_IsRejectedBeforeReading(bool editingContent)
    {
        storage.IsMember = false;
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => Execute(editingContent));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.TeamNotFound));
        Assert.That(storage.ReminderRead, Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Edit_CommitFailure_PreservesOriginal(bool editingContent)
    {
        storage.CommitFailure = new InvalidOperationException("Commit failed");
        var before = ReminderDetails.From(storage.Saved!);
        var error = Assert.ThrowsAsync<InvalidOperationException>(() => Execute(editingContent));
        Assert.That(error, Is.SameAs(storage.CommitFailure));
        Assert.That(ReminderDetails.From(storage.Saved!), Is.EqualTo(before));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Edit_Cancelled_DoesNotOpenTransaction(bool editingContent)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => { _ = Execute(editingContent, cancellation.Token); });
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    private Task<ReminderDetails> Execute(bool editingContent, CancellationToken token = default)
    {
        return editingContent
            ? content.ExecuteAsync(ContentCommand(), userId, token)
            : schedule.ExecuteAsync(ScheduleCommand(), userId, token);
    }

    private UpdateReminderContentCommand ContentCommand()
    {
        return new UpdateReminderContentCommand(teamId, storage.Saved!.Id, storage.Saved.Version,
            new OptionalField<string>(" Новое название "));
    }

    private ChangeReminderScheduleCommand ScheduleCommand()
    {
        return new ChangeReminderScheduleCommand(teamId, storage.Saved!.Id, storage.Saved.Version,
            new DateOnly(2026, 12, 7), new TimeOnly(9, 0), "Asia/Yekaterinburg", RepeatUnit.None, null, null);
    }

    private Reminder Reminder(ReminderStatus status = ReminderStatus.Active)
    {
        var reminder = new Reminder(Guid.NewGuid(), teamId, "Название", "Текст",
            new ReminderSchedule(new DateOnly(2026, 12, 5), new TimeOnly(9, 0), "Asia/Yekaterinburg", RepeatUnit.None,
                null, null), Guid.NewGuid(), CreatedAt);
        if (status == ReminderStatus.Paused)
            reminder.Pause(CreatedAt);
        if (status == ReminderStatus.Completed)
            reminder.AdvanceSchedule(reminder.NextOccurrenceAt!.Value);
        return reminder;
    }

    private sealed class Clock : TimeProvider
    {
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

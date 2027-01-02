using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Persistence.Channels;
using ReminderService.Application.Errors;
using ReminderService.Application.Reminders;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.UnitTests.ApplicationTests.RemindersTests;

public class CreateReminderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
    private readonly Guid teamId = Guid.NewGuid();
    private readonly Guid userId = Guid.NewGuid();
    private CreateReminder scenario = null!;
    private Storage storage = null!;

    [SetUp]
    public void SetUp()
    {
        storage = new Storage();
        scenario = new CreateReminder(storage, storage, storage, storage, storage, new Clock());
    }

    [Test]
    public async Task Execute_ValidRequest_SavesAndReturnsServerFields()
    {
        var command = Command();
        var result = await scenario.ExecuteAsync(command, userId, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Id, Is.Not.EqualTo(Guid.Empty));
            Assert.That(result.TeamId, Is.EqualTo(teamId));
            Assert.That(result.Title, Is.EqualTo("Напоминание"));
            Assert.That(result.Text, Is.EqualTo(command.Text));
            Assert.That(result.CreatedByUserId, Is.EqualTo(userId));
            Assert.That(result.Status, Is.EqualTo(ReminderStatus.Active));
            Assert.That(result.Version, Is.EqualTo(1));
            Assert.That(result.CreatedAt, Is.EqualTo(Now));
            Assert.That(result.UpdatedAt, Is.EqualTo(Now));
            Assert.That(result.NextOccurrenceAt, Is.EqualTo(Now.AddDays(1)));
            Assert.That(storage.Saved?.Id, Is.EqualTo(result.Id));
            Assert.That(storage.CheckedTeamId, Is.EqualTo(teamId));
            Assert.That(storage.CheckedUserId, Is.EqualTo(userId));
        });
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public void Execute_TeamUnavailable_ReturnsSameError(bool teamExists, bool isMember)
    {
        storage.TeamExists = teamExists;
        storage.IsMember = isMember;
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() =>
            scenario.ExecuteAsync(Command(), userId, CancellationToken.None));
        Assert.Multiple(() =>
        {
            Assert.That(error!.Error, Is.EqualTo(ApplicationError.TeamNotFound));
            Assert.That(storage.ChannelChecked, Is.False);
            Assert.That(storage.Saved, Is.Null);
        });
    }

    [Test]
    public void Execute_NoActiveChannels_DoesNotSave()
    {
        storage.HasActiveChannel = false;
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() =>
            scenario.ExecuteAsync(Command(), userId, CancellationToken.None));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.NoActiveChannels));
        Assert.That(storage.Saved, Is.Null);
    }

    [TestCase("title")]
    [TestCase("text")]
    [TestCase("timeZoneId")]
    [TestCase("repeatUnit")]
    [TestCase("repeatInterval")]
    [TestCase("endLocalDate")]
    [TestCase("startLocalDate")]
    [TestCase("teamId")]
    public void Execute_InvalidInput_ReportsFieldWithoutSaving(string field)
    {
        var command = field switch
        {
            "title" => Command() with { Title = "\n" },
            "text" => Command() with { Text = new string('a', 3801) },
            "timeZoneId" => Command() with { TimeZoneId = "Invalid/Zone" },
            "repeatUnit" => Command() with { RepeatUnit = (RepeatUnit)999 },
            "repeatInterval" => Command() with { RepeatUnit = RepeatUnit.Day, RepeatInterval = 0 },
            "endLocalDate" => Command() with { EndLocalDate = new DateOnly(2026, 12, 1) },
            "startLocalDate" => Command() with { StartLocalDate = new DateOnly(2026, 12, 2) },
            "teamId" => Command() with { TeamId = Guid.Empty },
            _ => throw new ArgumentOutOfRangeException(nameof(field))
        };
        var error = Assert.ThrowsAsync<ApplicationValidationException>(() =>
            scenario.ExecuteAsync(command, userId, CancellationToken.None));
        Assert.Multiple(() =>
        {
            Assert.That(error!.Error, Is.EqualTo(ApplicationError.ValidationError));
            Assert.That(error.Errors.ContainsKey(field), Is.True);
            Assert.That(storage.Saved, Is.Null);
        });
    }

    [Test]
    public void Execute_Cancelled_DoesNotSave()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.ThrowsAsync<OperationCanceledException>(() =>
            scenario.ExecuteAsync(Command(), userId, cancellation.Token));
        Assert.That(storage.Saved, Is.Null);
    }

    [Test]
    public void Execute_StorageFailure_PropagatesOriginalException()
    {
        storage.SaveError = new InvalidOperationException("Storage failed");
        var error = Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.ExecuteAsync(Command(), userId, CancellationToken.None));
        Assert.That(error, Is.SameAs(storage.SaveError));
        Assert.That(storage.Saved, Is.Null);
    }

    private CreateReminderCommand Command()
    {
        return new CreateReminderCommand(
            teamId, " Напоминание ", " Текст\nсообщения ", new DateOnly(2026, 12, 3),
            new TimeOnly(15, 0), "Asia/Yekaterinburg", RepeatUnit.None, null, null);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    private sealed class Storage : ITeamRepository, ITeamMemberRepository,
        IDeliveryChannelRepository, IReminderRepository, ITransactionRunner
    {
        private Reminder? pending;
        private bool teamLocked;
        private bool transactionActive;

        public bool TeamExists { get; set; } = true;
        public bool IsMember { get; set; } = true;
        public bool HasActiveChannel { get; set; } = true;
        public bool ChannelChecked { get; private set; }
        public Guid CheckedTeamId { get; private set; }
        public Guid CheckedUserId { get; private set; }
        public Reminder? Saved { get; private set; }
        public Exception? SaveError { get; set; }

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

        public Task<bool> HasActiveAsync(Guid id, CancellationToken cancellationToken)
        {
            Assert.That(teamLocked, Is.True);
            Assert.That(id, Is.EqualTo(CheckedTeamId));
            ChannelChecked = true;
            return Task.FromResult(HasActiveChannel);
        }

        Task<DeliveryChannel?> IDeliveryChannelRepository.GetForTeamUpdateAsync(
            Guid teamId, Guid channelId, CancellationToken cancellationToken, bool includeDeleted)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<DeliveryChannel>> ListActiveAsync(Guid id, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<Reminder?> GetForTeamUpdateAsync(
            Guid teamId, Guid reminderId, CancellationToken cancellationToken, bool includeDeleted)
        {
            throw new NotSupportedException();
        }

        public Task<Reminder?> GetNextDueForUpdateAsync(DateTimeOffset dueAt, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task AddAsync(Reminder reminder, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive && teamLocked, Is.True);
            pending = reminder;
            return Task.CompletedTask;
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
            Assert.That(id, Is.EqualTo(CheckedTeamId));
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
            CheckedTeamId = id;
            teamLocked = TeamExists;
            return Task.FromResult(TeamExists);
        }

        public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
        {
            transactionActive = true;
            try
            {
                var result = await action(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (SaveError is not null)
                    throw SaveError;
                Saved = pending;
                return result;
            }
            finally
            {
                pending = null;
                teamLocked = false;
                transactionActive = false;
            }
        }
    }
}

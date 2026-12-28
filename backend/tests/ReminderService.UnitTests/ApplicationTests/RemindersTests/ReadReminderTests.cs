using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Common;
using ReminderService.Application.Errors;
using ReminderService.Application.Reminders;
using ReminderService.Application.Teams;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Scheduling;

namespace ReminderService.UnitTests.ApplicationTests.RemindersTests;

public class ReadReminderTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private readonly Guid teamId = Guid.NewGuid();
    private readonly Guid userId = Guid.NewGuid();
    private GetReminder get = null!;
    private ListReminders list = null!;
    private Storage storage = null!;

    [SetUp]
    public void SetUp()
    {
        storage = new Storage();
        var access = new TeamAccessService(storage, storage);
        list = new ListReminders(storage, access, storage);
        get = new GetReminder(storage, access, storage);
    }

    [Test]
    public async Task Get_ReturnsCompleteSnapshotIncludingAuthorAndSchedule()
    {
        var reminder = Reminder();
        storage.Reminders.Add(reminder);
        var result = await get.ExecuteAsync(teamId, reminder.Id, userId);
        Assert.Multiple(() =>
        {
            Assert.That(result.Id, Is.EqualTo(reminder.Id));
            Assert.That(result.TeamId, Is.EqualTo(teamId));
            Assert.That(result.Title, Is.EqualTo("Ротация секретов"));
            Assert.That(result.Text, Is.EqualTo(" Текст\nнапоминания "));
            Assert.That(result.StartLocalDate, Is.EqualTo(new DateOnly(2026, 12, 5)));
            Assert.That(result.LocalTime, Is.EqualTo(new TimeOnly(9, 0)));
            Assert.That(result.TimeZoneId, Is.EqualTo("Asia/Yekaterinburg"));
            Assert.That(result.RepeatUnit, Is.EqualTo(RepeatUnit.None));
            Assert.That(result.RepeatInterval, Is.Null);
            Assert.That(result.EndLocalDate, Is.Null);
            Assert.That(result.NextOccurrenceAt, Is.EqualTo(new DateTimeOffset(2026, 12, 5, 4, 0, 0, TimeSpan.Zero)));
            Assert.That(result.Status, Is.EqualTo(ReminderStatus.Active));
            Assert.That(result.CreatedByUserId, Is.EqualTo(reminder.CreatedByUserId));
            Assert.That(result.CreatedByUserId, Is.Not.EqualTo(userId));
            Assert.That(result.Version, Is.EqualTo(1));
            Assert.That(result.CreatedAt, Is.EqualTo(CreatedAt));
            Assert.That(result.UpdatedAt, Is.EqualTo(CreatedAt));
        });
        reminder.UpdateContent("Новое название", "Другой текст", CreatedAt.AddMinutes(1));
        Assert.That(result.Title, Is.EqualTo("Ротация секретов"));
        Assert.That(result.Version, Is.EqualTo(1));
    }

    [TestCase(ReminderStatus.Active)]
    [TestCase(ReminderStatus.Paused)]
    [TestCase(ReminderStatus.Completed)]
    public async Task Get_VisibleStates_AreAvailableWithoutChannelCheck(ReminderStatus status)
    {
        var reminder = Reminder(status: status);
        storage.Reminders.Add(reminder);
        Assert.That((await get.ExecuteAsync(teamId, reminder.Id, userId)).Status, Is.EqualTo(status));
    }

    [TestCase("missing")]
    [TestCase("deleted")]
    [TestCase("otherTeam")]
    public void Get_UnavailableReminder_ReturnsSameNotFoundError(string reason)
    {
        var reminder = Reminder(otherTeam: reason == "otherTeam",
            status: reason == "deleted" ? ReminderStatus.Deleted : ReminderStatus.Active);
        if (reason != "missing")
            storage.Reminders.Add(reminder);
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => get.ExecuteAsync(teamId, reminder.Id, userId));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.ReminderNotFound));
    }

    [Test]
    public async Task List_DefaultQuery_ExcludesDeletedAndOtherTeams()
    {
        storage.Reminders.AddRange([
            Reminder(), Reminder(status: ReminderStatus.Paused), Reminder(status: ReminderStatus.Completed),
            Reminder(status: ReminderStatus.Deleted), Reminder(otherTeam: true)
        ]);
        var result = await list.ExecuteAsync(teamId, userId);
        Assert.That(result.Page, Is.EqualTo(1));
        Assert.That(result.PageSize, Is.EqualTo(20));
        Assert.That(result.TotalCount, Is.EqualTo(3));
        Assert.That(result.Items.Select(x => x.Status), Is.EquivalentTo(new[]
            { ReminderStatus.Active, ReminderStatus.Paused, ReminderStatus.Completed }));
        Assert.That(storage.CheckedUserId, Is.EqualTo(userId));
    }

    [Test]
    public async Task List_CombinesStatusAndNormalizedCaseInsensitiveSearch()
    {
        var expected = Reminder("Ротация СЕКРЕТОВ", ReminderStatus.Paused);
        storage.Reminders.AddRange([expected, Reminder(), Reminder("Проверка копий", ReminderStatus.Paused)]);
        var query = new ListRemindersQuery(Status: ReminderStatus.Paused, Search: "  секрет  ");
        var result = await list.ExecuteAsync(teamId, userId, query);
        Assert.That(result.Items.Single().Id, Is.EqualTo(expected.Id));
        Assert.That(storage.LastQuery!.Search, Is.EqualTo("секрет"));
        Assert.That(query.Search, Is.EqualTo("  секрет  "));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  \t\n ")]
    public async Task List_EmptySearch_IsNormalizedToNull(string? search)
    {
        storage.Reminders.Add(Reminder());
        Assert.That((await list.ExecuteAsync(teamId, userId, new ListRemindersQuery(Search: search))).TotalCount,
            Is.EqualTo(1));
        Assert.That(storage.LastQuery!.Search, Is.Null);
    }

    [Test]
    public async Task List_SearchContainingWildcardCharacters_IsLiteralSubstring()
    {
        var expected = Reminder("Проверить %_\\ запись");
        storage.Reminders.AddRange([expected, Reminder("Любое название")]);
        var result = await list.ExecuteAsync(teamId, userId, new ListRemindersQuery(Search: "%_\\"));
        Assert.That(result.Items.Single().Id, Is.EqualTo(expected.Id));
    }

    [Test]
    public async Task List_SortsByCreationThenIdAndCountsBeforePagination()
    {
        var earlier = Reminder(createdAt: CreatedAt.AddMinutes(-1));
        storage.Reminders.AddRange([Reminder(), earlier, Reminder(), Reminder()]);
        var expected = storage.Reminders.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Skip(1).Take(2)
            .Select(x => x.Id);
        var result = await list.ExecuteAsync(teamId, userId, new ListRemindersQuery(2, 1));
        Assert.That(result.TotalCount, Is.EqualTo(4));
        Assert.That(result.Items.Single().Id, Is.EqualTo(expected.First()));
    }

    [Test]
    public async Task List_LargePage_PreservesTotalAndUsesLongOffset()
    {
        storage.Reminders.Add(Reminder());
        var query = new ListRemindersQuery(int.MaxValue, 100);
        Assert.That(query.Offset, Is.EqualTo(214748364600L));
        var result = await list.ExecuteAsync(teamId, userId, query);
        Assert.That(result.Items, Is.Empty);
        Assert.That(result.Page, Is.EqualTo(int.MaxValue));
        Assert.That(result.PageSize, Is.EqualTo(100));
        Assert.That(result.TotalCount, Is.EqualTo(1));
    }

    [Test]
    public async Task List_NoMatches_ReturnsEmptyPage()
    {
        storage.Reminders.Add(Reminder());
        var result = await list.ExecuteAsync(teamId, userId, new ListRemindersQuery(Search: "нет совпадений"));
        Assert.That(result.Items, Is.Empty);
        Assert.That(result.TotalCount, Is.Zero);
    }

    [TestCase("page")]
    [TestCase("pageSize")]
    [TestCase("status")]
    [TestCase("unknownStatus")]
    [TestCase("search")]
    public void List_InvalidQuery_ReportsFieldBeforeTransaction(string invalid)
    {
        var query = invalid switch
        {
            "page" => new ListRemindersQuery(0),
            "pageSize" => new ListRemindersQuery(PageSize: 101),
            "status" => new ListRemindersQuery(Status: ReminderStatus.Deleted),
            "unknownStatus" => new ListRemindersQuery(Status: (ReminderStatus)999),
            _ => new ListRemindersQuery(Search: string.Concat(Enumerable.Repeat("😀", 101)))
        };
        var error = Assert.Throws<ApplicationValidationException>(() => list.ExecuteAsync(teamId, userId, query));
        Assert.That(error!.Errors.ContainsKey(invalid == "unknownStatus" ? "status" : invalid), Is.True);
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [Test]
    public async Task List_SearchLimit_IsCheckedAfterTrimming()
    {
        var query = new ListRemindersQuery(Search: " " + new string('a', 200) + " ");
        await list.ExecuteAsync(teamId, userId, query);
        Assert.That(storage.LastQuery!.Search, Has.Length.EqualTo(200));
    }

    [Test]
    public void Get_EmptyReminderId_ReportsField()
    {
        var error = Assert.Throws<ApplicationValidationException>(() => get.ExecuteAsync(teamId, Guid.Empty, userId));
        Assert.That(error!.Errors.ContainsKey("reminderId"), Is.True);
    }

    [TestCase(true, false, true)]
    [TestCase(false, false, true)]
    [TestCase(true, true, false)]
    [TestCase(false, true, false)]
    public void Read_TeamUnavailable_HidesReminders(bool listing, bool exists, bool member)
    {
        storage.TeamExists = exists;
        storage.IsMember = member;
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => listing
            ? list.ExecuteAsync(teamId, userId)
            : get.ExecuteAsync(teamId, Guid.NewGuid(), userId));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.TeamNotFound));
        Assert.That(storage.ReaderCalled, Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Read_Cancelled_DoesNotOpenTransaction(bool listing)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
        {
            if (listing)
                _ = list.ExecuteAsync(teamId, userId, cancellationToken: cancellation.Token);
            else
                _ = get.ExecuteAsync(teamId, Guid.NewGuid(), userId, cancellation.Token);
        });
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    private Reminder Reminder(string title = "Ротация секретов", ReminderStatus status = ReminderStatus.Active,
        bool otherTeam = false, DateTimeOffset? createdAt = null)
    {
        var reminder = new Reminder(Guid.NewGuid(), otherTeam ? Guid.NewGuid() : teamId, title, " Текст\nнапоминания ",
            new ReminderSchedule(new DateOnly(2026, 12, 5), new TimeOnly(9, 0), "Asia/Yekaterinburg", RepeatUnit.None,
                null, null), Guid.NewGuid(), createdAt ?? CreatedAt);
        switch (status)
        {
            case ReminderStatus.Paused:
                reminder.Pause(CreatedAt);
                break;
            case ReminderStatus.Completed:
                reminder.AdvanceSchedule(reminder.NextOccurrenceAt!.Value);
                break;
            case ReminderStatus.Deleted:
                reminder.Delete(CreatedAt);
                break;
        }

        return reminder;
    }

    private sealed class Storage : IReminderReader, ITeamRepository, ITeamMemberRepository, ITransactionRunner
    {
        private Guid lockedTeam;
        private bool transactionActive;

        public List<Reminder> Reminders { get; } = [];
        public bool TeamExists { get; set; } = true;
        public bool IsMember { get; set; } = true;
        public bool ReaderCalled { get; private set; }
        public Guid CheckedUserId { get; private set; }
        public ListRemindersQuery? LastQuery { get; private set; }
        public int TransactionCount { get; private set; }

        public Task<PagedResult<ReminderDetails>> ListAsync(Guid teamId, ListRemindersQuery query,
            CancellationToken cancellationToken)
        {
            AssertAccess(teamId);
            LastQuery = query;
            var matching = Reminders.Where(x => x.TeamId == teamId && x.Status != ReminderStatus.Deleted
                                                                   && (!query.Status.HasValue ||
                                                                       x.Status == query.Status)
                                                                   && (query.Search is null ||
                                                                       x.Title.Contains(query.Search,
                                                                           StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).ToArray();
            var items = matching.Where((_, index) => index >= query.Offset).Take(query.PageSize)
                .Select(ReminderDetails.From).ToArray();
            return Task.FromResult(new PagedResult<ReminderDetails>(items, query.Page, query.PageSize,
                matching.LongLength));
        }

        public Task<ReminderDetails?> GetForTeamAsync(Guid teamId, Guid reminderId, CancellationToken cancellationToken)
        {
            AssertAccess(teamId);
            var found = Reminders.SingleOrDefault(x =>
                x.TeamId == teamId && x.Id == reminderId && x.Status != ReminderStatus.Deleted);
            return Task.FromResult(found is null ? null : ReminderDetails.From(found));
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
            Assert.That(id, Is.EqualTo(lockedTeam));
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
            lockedTeam = id;
            return Task.FromResult(TeamExists);
        }

        public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.False);
            transactionActive = true;
            TransactionCount++;
            try
            {
                return await action(cancellationToken);
            }
            finally
            {
                transactionActive = false;
            }
        }

        private void AssertAccess(Guid teamId)
        {
            Assert.That(transactionActive && TeamExists && IsMember, Is.True);
            Assert.That(teamId, Is.EqualTo(lockedTeam));
            ReaderCalled = true;
        }
    }
}

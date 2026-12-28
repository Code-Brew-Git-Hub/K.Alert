using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Common;
using ReminderService.Application.Deliveries;
using ReminderService.Application.Errors;
using ReminderService.Application.History;
using ReminderService.Application.Teams;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;

namespace ReminderService.UnitTests.ApplicationTests.HistoryTests;

public class OccurrenceHistoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private readonly Guid teamId = Guid.NewGuid();
    private readonly Guid userId = Guid.NewGuid();
    private GetOccurrenceDetails details = null!;
    private ListOccurrences list = null!;
    private Storage storage = null!;

    [SetUp]
    public void SetUp()
    {
        storage = new Storage();
        var access = new TeamAccessService(storage, storage);
        list = new ListOccurrences(storage, access, storage);
        details = new GetOccurrenceDetails(storage, access, storage);
    }

    [Test]
    public async Task List_DefaultsAndEmptyHistory_ReturnsFirstPage()
    {
        var result = await list.ExecuteAsync(teamId, userId);
        Assert.That(result.Page, Is.EqualTo(1));
        Assert.That(result.PageSize, Is.EqualTo(20));
        Assert.That(result.TotalCount, Is.Zero);
        Assert.That(result.Items, Is.Empty);
        Assert.That(storage.CheckedUserId, Is.EqualTo(userId));
    }

    [Test]
    public async Task List_FiltersAreCombinedWithInclusiveTimeBoundaries()
    {
        var reminderId = Guid.NewGuid();
        var first = Entry(scheduledAt: Now.AddDays(-1), reminderId: reminderId);
        var last = Entry(scheduledAt: Now, reminderId: reminderId);
        storage.Entries.AddRange([
            first, last, Entry(scheduledAt: Now.AddDays(-2), reminderId: reminderId),
            Entry(scheduledAt: Now, reminderId: Guid.NewGuid()),
            Entry(true, Now, reminderId)
        ]);
        var query = new ListOccurrencesQuery(ReminderId: reminderId, ScheduledFrom: Now.AddDays(-1), ScheduledTo: Now);
        var result = await list.ExecuteAsync(teamId, userId, query);
        Assert.That(result.TotalCount, Is.EqualTo(2));
        Assert.That(result.Items.Select(x => x.Id),
            Is.EqualTo(new[] { last.Data.Occurrence.Id, first.Data.Occurrence.Id }));
    }

    [Test]
    public async Task List_EqualBoundaries_ReturnsExactScheduledTime()
    {
        var entry = Entry(scheduledAt: Now);
        storage.Entries.AddRange([entry, Entry(scheduledAt: Now.AddSeconds(-1))]);
        var result = await list.ExecuteAsync(teamId, userId,
            new ListOccurrencesQuery(ScheduledFrom: Now, ScheduledTo: Now));
        Assert.That(result.Items.Single().Id, Is.EqualTo(entry.Data.Occurrence.Id));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task List_OneSidedPeriod_AppliesAvailableBoundary(bool lowerBound)
    {
        storage.Entries.AddRange([Entry(scheduledAt: Now), Entry(scheduledAt: Now.AddDays(-1))]);
        var query = lowerBound
            ? new ListOccurrencesQuery(ScheduledFrom: Now)
            : new ListOccurrencesQuery(ScheduledTo: Now.AddDays(-1));
        Assert.That((await list.ExecuteAsync(teamId, userId, query)).Items, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task List_PaginationAndEqualTimes_UsesIdOrderAndTotalBeforePaging()
    {
        storage.Entries.AddRange(Enumerable.Range(0, 5).Select(_ => Entry()));
        var expected = storage.Entries.OrderBy(x => x.Data.Occurrence.Id).Skip(2).Take(2)
            .Select(x => x.Data.Occurrence.Id);
        var result = await list.ExecuteAsync(teamId, userId, new ListOccurrencesQuery(2, 2));
        Assert.That(result.TotalCount, Is.EqualTo(5));
        Assert.That(result.Items.Select(x => x.Id), Is.EqualTo(expected));
    }

    [Test]
    public async Task List_VeryLargePage_ReturnsEmptyAndDoesNotOverflowOffset()
    {
        storage.Entries.Add(Entry());
        var query = new ListOccurrencesQuery(int.MaxValue, 100);
        Assert.That(query.Offset, Is.EqualTo(214748364600L));
        var result = await list.ExecuteAsync(teamId, userId, query);
        Assert.That(result.Page, Is.EqualTo(int.MaxValue));
        Assert.That(result.TotalCount, Is.EqualTo(1));
        Assert.That(result.Items, Is.Empty);
    }

    [Test]
    public async Task List_OtherTeamReminderFilter_ReturnsEmpty()
    {
        var other = Entry(true);
        storage.Entries.Add(other);
        var result = await list.ExecuteAsync(teamId, userId,
            new ListOccurrencesQuery(ReminderId: other.Data.Occurrence.ReminderId));
        Assert.That(result.Items, Is.Empty);
        Assert.That(result.TotalCount, Is.Zero);
    }

    [Test]
    public async Task Details_SummarizesAllStatesAndProjectsSortedSnapshots()
    {
        var entry = Entry();
        foreach (var status in Enum.GetValues<DeliveryStatus>())
            entry.Data.Deliveries.Add(Delivery(entry.Data.Occurrence.Id, status));
        storage.Entries.Add(entry);
        var result = await details.ExecuteAsync(teamId, entry.Data.Occurrence.Id, userId);
        Assert.Multiple(() =>
        {
            Assert.That(result.TitleSnapshot, Is.EqualTo("Снимок названия"));
            Assert.That(result.TextSnapshot, Is.EqualTo(" Текст\nсообщения "));
            Assert.That(result.ScheduledAt, Is.EqualTo(entry.Data.Occurrence.ScheduledAt));
            Assert.That(result.CreatedAt, Is.EqualTo(entry.Data.Occurrence.CreatedAt));
            Assert.That(result.DeliverySummary, Is.EqualTo(new DeliverySummary(6, 1, 1, 1, 1, 1, 1)));
            Assert.That(result.IsFullyDelivered, Is.False);
            Assert.That(result.IsSkipped, Is.False);
            Assert.That(result.Deliveries.Select(x => x.Id), Is.Ordered);
            Assert.That(result.Deliveries.All(x => x.ChatId == "-1001234567890"), Is.True);
            Assert.That(result.Deliveries.All(x => x.ChannelName == "Текущее имя канала"), Is.True);
        });
        var listing = await list.ExecuteAsync(teamId, userId);
        Assert.That(listing.Items.Single().DeliverySummary, Is.EqualTo(result.DeliverySummary));
    }

    [Test]
    public async Task Details_DifferentCreationTimes_SortsByTimeBeforeId()
    {
        var entry = Entry();
        var later = Delivery(entry.Data.Occurrence.Id, DeliveryStatus.Pending, Now.AddMinutes(2));
        var earlier = Delivery(entry.Data.Occurrence.Id, DeliveryStatus.Pending, Now.AddMinutes(1));
        entry.Data.Deliveries.AddRange([later, earlier]);
        storage.Entries.Add(entry);
        var result = await details.ExecuteAsync(teamId, entry.Data.Occurrence.Id, userId);
        Assert.That(result.Deliveries.Select(x => x.Id), Is.EqualTo(new[] { earlier.Delivery.Id, later.Delivery.Id }));
    }

    [TestCase(0, 0, false, true)]
    [TestCase(2, 0, true, false)]
    [TestCase(1, 1, false, false)]
    public async Task Details_DeliveryFlags_HandleEmptySentAndCancelled(
        int sent, int cancelled, bool fullyDelivered, bool skipped)
    {
        var entry = Entry();
        entry.Data.Deliveries.AddRange(Enumerable.Range(0, sent)
            .Select(_ => Delivery(entry.Data.Occurrence.Id, DeliveryStatus.Sent)));
        entry.Data.Deliveries.AddRange(Enumerable.Range(0, cancelled)
            .Select(_ => Delivery(entry.Data.Occurrence.Id, DeliveryStatus.Cancelled)));
        storage.Entries.Add(entry);
        var result = await details.ExecuteAsync(teamId, entry.Data.Occurrence.Id, userId);
        Assert.That(result.IsFullyDelivered, Is.EqualTo(fullyDelivered));
        Assert.That(result.IsSkipped, Is.EqualTo(skipped));
        Assert.That(result.DeliverySummary.TotalCount, Is.EqualTo(sent + cancelled));
    }

    [Test]
    public async Task Details_LaterDeliveryChanges_DoNotChangeReturnedSnapshot()
    {
        var entry = Entry();
        var pending = Delivery(entry.Data.Occurrence.Id, DeliveryStatus.Pending);
        entry.Data.Deliveries.Add(pending);
        storage.Entries.Add(entry);
        var result = await details.ExecuteAsync(teamId, entry.Data.Occurrence.Id, userId);
        pending.Delivery.Claim(Guid.NewGuid(), Now.AddMinutes(5), Now);
        Assert.That(result.Deliveries.Single().Status, Is.EqualTo(DeliveryStatus.Pending));
        Assert.That(result.DeliverySummary.PendingCount, Is.EqualTo(1));
        Assert.That(result.DeliverySummary.ProcessingCount, Is.Zero);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Details_MissingOrOtherTeamOccurrence_IsNotFound(bool otherTeam)
    {
        var entry = Entry(otherTeam);
        if (otherTeam)
            storage.Entries.Add(entry);
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() =>
            details.ExecuteAsync(teamId, entry.Data.Occurrence.Id, userId));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.OccurrenceNotFound));
    }

    [TestCase(true, false, true)]
    [TestCase(false, false, true)]
    [TestCase(true, true, false)]
    [TestCase(false, true, false)]
    public void History_TeamUnavailable_DoesNotReadHistory(bool listing, bool exists, bool member)
    {
        storage.TeamExists = exists;
        storage.IsMember = member;
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => listing
            ? list.ExecuteAsync(teamId, userId)
            : details.ExecuteAsync(teamId, Guid.NewGuid(), userId));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.TeamNotFound));
        Assert.That(storage.HistoryRead, Is.False);
    }

    [TestCase("page")]
    [TestCase("pageSize")]
    [TestCase("reminderId")]
    [TestCase("scheduledFrom")]
    [TestCase("scheduledTo")]
    public void List_InvalidQuery_ReportsField(string field)
    {
        var query = field switch
        {
            "page" => new ListOccurrencesQuery(0),
            "pageSize" => new ListOccurrencesQuery(PageSize: 101),
            "reminderId" => new ListOccurrencesQuery(ReminderId: Guid.Empty),
            "scheduledFrom" => new ListOccurrencesQuery(ScheduledFrom: Now.ToOffset(TimeSpan.FromHours(5))),
            _ => new ListOccurrencesQuery(ScheduledFrom: Now, ScheduledTo: Now.AddSeconds(-1))
        };
        var error = Assert.Throws<ApplicationValidationException>(() => list.ExecuteAsync(teamId, userId, query));
        Assert.That(error!.Errors.ContainsKey(field), Is.True);
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [Test]
    public void Details_EmptyId_ReportsField()
    {
        var error =
            Assert.Throws<ApplicationValidationException>(() => details.ExecuteAsync(teamId, Guid.Empty, userId));
        Assert.That(error!.Errors.ContainsKey("occurrenceId"), Is.True);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void History_Cancellation_DoesNotOpenTransaction(bool listing)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
        {
            if (listing)
                _ = list.ExecuteAsync(teamId, userId, cancellationToken: cancellation.Token);
            else
                _ = details.ExecuteAsync(teamId, Guid.NewGuid(), userId, cancellation.Token);
        });
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    private StoredOccurrence Entry(bool anotherTeam = false, DateTimeOffset? scheduledAt = null,
        Guid? reminderId = null)
    {
        return new StoredOccurrence(anotherTeam ? Guid.NewGuid() : teamId,
            new HistoryData(new ReminderOccurrence(Guid.NewGuid(), reminderId ?? Guid.NewGuid(), scheduledAt ?? Now,
                "Снимок названия", " Текст\nсообщения ", Now.AddMinutes(5)), []));
    }

    private static DeliveryForManagement Delivery(Guid occurrenceId, DeliveryStatus status,
        DateTimeOffset? createdAt = null)
    {
        var creation = createdAt ?? Now;
        var delivery = new Delivery(Guid.NewGuid(), occurrenceId, Guid.NewGuid(), ChannelType.Telegram,
            "{\"chatId\":\"-1001234567890\"}", creation);
        if (status != DeliveryStatus.Pending)
        {
            var token = Guid.NewGuid();
            delivery.Claim(token, creation.AddMinutes(5), creation);
            switch (status)
            {
                case DeliveryStatus.Sent:
                    delivery.MarkSent(token, creation, creation, "155");
                    break;
                case DeliveryStatus.RetryScheduled:
                    delivery.ScheduleRetry(token, "Ошибка", creation.AddMinutes(1), creation);
                    break;
                case DeliveryStatus.Blocked:
                case DeliveryStatus.Cancelled:
                    delivery.Block(token, "Ошибка", creation);
                    if (status == DeliveryStatus.Cancelled)
                        delivery.Cancel(creation);
                    break;
            }
        }

        return new DeliveryForManagement(delivery, "Текущее имя канала");
    }

    private sealed record HistoryData(ReminderOccurrence Occurrence, List<DeliveryForManagement> Deliveries);

    private sealed record StoredOccurrence(Guid TeamId, HistoryData Data);

    private sealed class Storage : IOccurrenceHistoryReader, ITeamRepository, ITeamMemberRepository, ITransactionRunner
    {
        private Guid lockedTeam;
        private bool transactionActive;

        public List<StoredOccurrence> Entries { get; } = [];
        public bool TeamExists { get; set; } = true;
        public bool IsMember { get; set; } = true;
        public bool HistoryRead { get; private set; }
        public Guid CheckedUserId { get; private set; }
        public int TransactionCount { get; private set; }

        public Task<PagedResult<OccurrenceListItem>> ListAsync(Guid teamId, ListOccurrencesQuery query,
            CancellationToken cancellationToken)
        {
            AssertAccess(teamId);
            var matching = Entries.Where(x => x.TeamId == teamId
                                              && (!query.ReminderId.HasValue ||
                                                  x.Data.Occurrence.ReminderId == query.ReminderId)
                                              && (!query.ScheduledFrom.HasValue ||
                                                  x.Data.Occurrence.ScheduledAt >= query.ScheduledFrom)
                                              && (!query.ScheduledTo.HasValue ||
                                                  x.Data.Occurrence.ScheduledAt <= query.ScheduledTo))
                .OrderByDescending(x => x.Data.Occurrence.ScheduledAt).ThenBy(x => x.Data.Occurrence.Id).ToArray();
            var items = matching.Where((_, index) => index >= query.Offset).Take(query.PageSize)
                .Select(x => new OccurrenceDetails(x.Data.Occurrence,
                    x.Data.Deliveries.Select(d => DeliveryDetails.From(d.Delivery, d.ChannelName)).ToArray()))
                .ToArray<OccurrenceListItem>();
            return Task.FromResult(
                new PagedResult<OccurrenceListItem>(items, query.Page, query.PageSize, matching.LongLength));
        }

        public Task<OccurrenceWithDeliveries?> GetForTeamAsync(Guid teamId, Guid occurrenceId,
            CancellationToken cancellationToken)
        {
            AssertAccess(teamId);
            var found = Entries.SingleOrDefault(x => x.TeamId == teamId && x.Data.Occurrence.Id == occurrenceId);
            return Task.FromResult(found is null
                ? null
                : new OccurrenceWithDeliveries(found.Data.Occurrence, found.Data.Deliveries));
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
            HistoryRead = true;
        }
    }
}

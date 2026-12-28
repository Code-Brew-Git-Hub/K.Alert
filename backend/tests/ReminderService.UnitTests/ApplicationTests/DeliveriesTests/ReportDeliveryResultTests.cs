using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Deliveries;
using ReminderService.Application.Errors;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.UnitTests.ApplicationTests.DeliveriesTests;

public class ReportDeliveryResultTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = CreatedAt.AddMinutes(1);
    private Guid claimToken;
    private Clock clock = null!;
    private ReportDeliveryResult scenario = null!;
    private Storage storage = null!;

    [SetUp]
    public void SetUp()
    {
        var delivery = new Delivery(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            ChannelType.Telegram, "{\"chatId\":\"-1001234567890\"}", CreatedAt);
        claimToken = Guid.NewGuid();
        delivery.Claim(claimToken, CreatedAt.AddMinutes(5), CreatedAt);
        storage = new Storage { Saved = delivery };
        clock = new Clock();
        scenario = new ReportDeliveryResult(storage, storage, new RetryPolicy(), clock);
    }

    [Test]
    public async Task Sent_SavesConfirmationTimeAndRetainsAttemptToken()
    {
        var command = Command(DeliveryOutcome.Sent) with { SentAt = Now.AddTicks(17) };
        await scenario.ExecuteAsync(command);
        var saved = storage.Saved!;
        Assert.Multiple(() =>
        {
            Assert.That(storage.Committed, Is.True);
            Assert.That(saved.Status, Is.EqualTo(DeliveryStatus.Sent));
            Assert.That(saved.SentAt, Is.EqualTo(Now.AddTicks(10)));
            Assert.That(saved.ExternalMessageId, Is.EqualTo("155"));
            Assert.That(saved.ClaimToken, Is.EqualTo(claimToken));
            Assert.That(saved.AttemptCount, Is.EqualTo(1));
            Assert.That(saved.UpdatedAt, Is.EqualTo(Now));
            Assert.That(saved.LeaseUntil, Is.Null);
            Assert.That(saved.NextAttemptAt, Is.Null);
            Assert.That(saved.LastError, Is.Null);
        });
    }

    [TestCase(DeliveryOutcome.RetryableFailure, DeliveryStatus.RetryScheduled)]
    [TestCase(DeliveryOutcome.Blocked, DeliveryStatus.Blocked)]
    public async Task Failure_SavesNormalizedReasonAndClearsLease(DeliveryOutcome outcome, DeliveryStatus status)
    {
        await scenario.ExecuteAsync(Command(outcome));
        var saved = storage.Saved!;
        Assert.That(saved.Status, Is.EqualTo(status));
        Assert.That(saved.LastError, Is.EqualTo("Причина ошибки"));
        Assert.That(saved.ClaimToken, Is.EqualTo(claimToken));
        Assert.That(saved.LeaseUntil, Is.Null);
        Assert.That(saved.NextAttemptAt,
            Is.EqualTo(outcome == DeliveryOutcome.RetryableFailure ? Now.AddMinutes(1) : null));
    }

    [Test]
    public async Task Retry_RespectsTelegramDelay()
    {
        await scenario.ExecuteAsync(Command(DeliveryOutcome.RetryableFailure) with { RetryAfterSeconds = 600 });
        Assert.That(storage.Saved!.NextAttemptAt, Is.EqualTo(Now.AddMinutes(10)));
    }

    [TestCase(DeliveryOutcome.Sent)]
    [TestCase(DeliveryOutcome.RetryableFailure)]
    [TestCase(DeliveryOutcome.Blocked)]
    public async Task RepeatedResult_AfterLeaseExpiration_PreservesSavedValues(DeliveryOutcome outcome)
    {
        var command = Command(outcome);
        await scenario.ExecuteAsync(command);
        var updatedAt = storage.Saved!.UpdatedAt;
        var nextAttemptAt = storage.Saved.NextAttemptAt;
        clock.Now = Now.AddHours(1);
        if (outcome != DeliveryOutcome.Sent)
            command = command with { Error = new DeliveryFailure("another_code", "Причина ошибки") };
        if (outcome == DeliveryOutcome.RetryableFailure)
            command = command with { RetryAfterSeconds = 3600 };
        await scenario.ExecuteAsync(command);
        Assert.That(storage.Saved!.UpdatedAt, Is.EqualTo(updatedAt));
        Assert.That(storage.Saved.NextAttemptAt, Is.EqualTo(nextAttemptAt));
        Assert.That(storage.Saved.AttemptCount, Is.EqualTo(1));
    }

    [Test]
    public async Task RepeatedSent_UsesMicrosecondPrecision()
    {
        var command = Command(DeliveryOutcome.Sent) with { SentAt = Now.AddTicks(11) };
        await scenario.ExecuteAsync(command);
        clock.Now = Now.AddHours(1);
        await scenario.ExecuteAsync(command with { SentAt = Now.AddTicks(19) });
        Assert.That(storage.Saved!.UpdatedAt, Is.EqualTo(Now));
    }

    [TestCase("time")]
    [TestCase("messageId")]
    [TestCase("outcome")]
    public async Task AcceptedSent_ChangedResult_Conflicts(string change)
    {
        var command = Command(DeliveryOutcome.Sent);
        await scenario.ExecuteAsync(command);
        var changed = change switch
        {
            "time" => command with { SentAt = Now.AddSeconds(1) },
            "messageId" => command with { ExternalMessageId = "999" },
            _ => Command(DeliveryOutcome.Blocked)
        };
        AssertDomainError(changed, DomainError.DeliveryResultConflict);
        Assert.That(storage.Saved!.Status, Is.EqualTo(DeliveryStatus.Sent));
    }

    [Test]
    public async Task AcceptedFailure_ChangedMessage_Conflicts()
    {
        await scenario.ExecuteAsync(Command(DeliveryOutcome.RetryableFailure));
        AssertDomainError(Command(DeliveryOutcome.RetryableFailure) with
        {
            Error = new DeliveryFailure("error", "Другая причина")
        }, DomainError.DeliveryResultConflict);
    }

    [TestCase(DeliveryOutcome.Sent)]
    [TestCase(DeliveryOutcome.RetryableFailure)]
    [TestCase(DeliveryOutcome.Blocked)]
    public void FirstResult_ExactlyAtLeaseEnd_IsExpired(DeliveryOutcome outcome)
    {
        clock.Now = CreatedAt.AddMinutes(5);
        AssertDomainError(Command(outcome), DomainError.DeliveryClaimExpired);
        Assert.That(storage.Saved!.Status, Is.EqualTo(DeliveryStatus.Processing));
    }

    [Test]
    public void Result_FromOldClaim_IsRejected()
    {
        clock.Now = CreatedAt.AddMinutes(5);
        storage.Saved!.Claim(Guid.NewGuid(), clock.Now.AddMinutes(5), clock.Now);
        AssertDomainError(Command(DeliveryOutcome.Sent), DomainError.DeliveryClaimMismatch);
    }

    [Test]
    public async Task Result_AfterManualResume_IsRejected()
    {
        await scenario.ExecuteAsync(Command(DeliveryOutcome.Blocked));
        storage.Saved!.Resume(Now);
        AssertDomainError(Command(DeliveryOutcome.Blocked), DomainError.DeliveryClaimMismatch);
    }

    [Test]
    public void MissingDelivery_ReportsNotFound()
    {
        var command = Command(DeliveryOutcome.Sent);
        storage.Saved = null;
        var error = Assert.ThrowsAsync<ApplicationErrorException>(() => scenario.ExecuteAsync(command));
        Assert.That(error!.Error, Is.EqualTo(ApplicationError.DeliveryNotFound));
    }

    [TestCase("deliveryId")]
    [TestCase("claimToken")]
    [TestCase("outcome")]
    [TestCase("sentAt")]
    [TestCase("error")]
    [TestCase("error.code")]
    [TestCase("error.message")]
    [TestCase("retryAfterSeconds")]
    public void InvalidInput_ReportsFieldBeforeTransaction(string field)
    {
        var command = field switch
        {
            "deliveryId" => Command(DeliveryOutcome.Sent) with { DeliveryId = Guid.Empty },
            "claimToken" => Command(DeliveryOutcome.Sent) with { ClaimToken = Guid.Empty },
            "outcome" => Command(DeliveryOutcome.Sent) with { Outcome = (DeliveryOutcome)999 },
            "sentAt" => Command(DeliveryOutcome.Sent) with { SentAt = null },
            "error" => Command(DeliveryOutcome.Blocked) with { Error = null },
            "error.code" => Command(DeliveryOutcome.Blocked) with { Error = new DeliveryFailure(" ", "message") },
            "error.message" => Command(DeliveryOutcome.Blocked) with
            {
                Error = new DeliveryFailure("error", new string('a', 1001))
            },
            _ => Command(DeliveryOutcome.RetryableFailure) with { RetryAfterSeconds = 0 }
        };
        var error = Assert.Throws<ApplicationValidationException>(() => scenario.ExecuteAsync(command));
        Assert.That(error!.Errors.ContainsKey(field), Is.True);
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [Test]
    public void Blocked_WithRetryDelay_IsInvalid()
    {
        Assert.Throws<ApplicationValidationException>(() => scenario.ExecuteAsync(
            Command(DeliveryOutcome.Blocked) with { RetryAfterSeconds = 60 }));
    }

    [Test]
    public void Sent_WithNonUtcTime_IsInvalid()
    {
        Assert.Throws<ApplicationValidationException>(() => scenario.ExecuteAsync(
            Command(DeliveryOutcome.Sent) with { SentAt = Now.ToOffset(TimeSpan.FromHours(5)) }));
    }

    [Test]
    public void CancelledRequest_DoesNotOpenTransaction()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            scenario.ExecuteAsync(Command(DeliveryOutcome.Sent), cancellation.Token));
        Assert.That(storage.TransactionCount, Is.Zero);
    }

    [Test]
    public void CommitFailure_DoesNotPersistResult()
    {
        storage.CommitFailure = new InvalidOperationException("Commit failed");
        var error = Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.ExecuteAsync(Command(DeliveryOutcome.Sent)));
        Assert.That(error, Is.SameAs(storage.CommitFailure));
        Assert.That(storage.Saved!.Status, Is.EqualTo(DeliveryStatus.Processing));
        Assert.That(storage.Saved.SentAt, Is.Null);
    }

    private void AssertDomainError(ReportDeliveryResultCommand command, DomainError expected)
    {
        var error = Assert.ThrowsAsync<DomainRuleException>(() => scenario.ExecuteAsync(command));
        Assert.That(error!.Error, Is.EqualTo(expected));
    }

    private ReportDeliveryResultCommand Command(DeliveryOutcome outcome)
    {
        return outcome == DeliveryOutcome.Sent
            ? new ReportDeliveryResultCommand(storage.Saved!.Id, claimToken, outcome, Now, "155")
            : new ReportDeliveryResultCommand(storage.Saved!.Id, claimToken, outcome,
                Error: new DeliveryFailure("telegram_error", " Причина ошибки "));
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = ReportDeliveryResultTests.Now;

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    private sealed class Storage : IDeliveryRepository, ITransactionRunner
    {
        private bool transactionActive;
        private Delivery? working;
        public Delivery? Saved { get; set; }
        public int TransactionCount { get; private set; }
        public bool Committed { get; private set; }
        public Exception? CommitFailure { get; set; }

        public Task<DeliveryForManagement?> GetForTeamUpdateAsync(
            Guid teamId, Guid deliveryId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<Delivery?> GetForUpdateAsync(Guid deliveryId, CancellationToken cancellationToken)
        {
            Assert.That(transactionActive, Is.True);
            return Task.FromResult(working?.Id == deliveryId ? working : null);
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

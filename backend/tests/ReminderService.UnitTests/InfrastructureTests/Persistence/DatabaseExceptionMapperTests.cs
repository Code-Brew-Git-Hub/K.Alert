using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Npgsql;
using ReminderService.Application.Errors;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Scheduling;
using ReminderService.Infrastructure.Persistence;
using ReminderService.Infrastructure.Persistence.Configurations;

namespace ReminderService.UnitTests.InfrastructureTests.Persistence;

public class DatabaseExceptionMapperTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void DuplicateEmail_PreservesOriginalException(bool wrapped)
    {
        var postgres = CreateError(PostgresErrorCodes.UniqueViolation, UserAccountConfiguration.UniqueEmailIndex);
        Exception original = wrapped ? new DbUpdateException("Save failed", postgres) : postgres;

        var mapped = DatabaseExceptionMapper.Map(original);

        Assert.That(mapped?.Error, Is.EqualTo(ApplicationError.EmailAlreadyExists));
        Assert.That(mapped?.InnerException, Is.SameAs(original));
    }

    [TestCase(PostgresErrorCodes.UniqueViolation, "ux_user_sessions_token_hash")]
    [TestCase(PostgresErrorCodes.ForeignKeyViolation, UserAccountConfiguration.UniqueEmailIndex)]
    [TestCase(PostgresErrorCodes.UniqueViolation, null)]
    public void OtherDatabaseErrors_AreNotMapped(string sqlState, string? constraint)
    {
        var postgres = CreateError(sqlState, constraint);

        Assert.That(DatabaseExceptionMapper.Map(postgres), Is.Null);
        Assert.That(DatabaseExceptionMapper.Map(new DbUpdateException("Save failed", postgres)), Is.Null);
    }

    [Test]
    public void ReminderConcurrency_ReturnsVersionConflict()
    {
        using var context = CreateContext();
        var schedule = new ReminderSchedule(new DateOnly(2030, 1, 1), TimeOnly.MinValue, "Etc/UTC",
            RepeatUnit.None, null, null);
        var reminder = new Reminder(Guid.NewGuid(), Guid.NewGuid(), "Название", "Текст", schedule,
            Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        var original = new ConcurrencyError(context.Entry(reminder));

        var mapped = DatabaseExceptionMapper.Map(original);

        Assert.That(mapped?.Error, Is.EqualTo(ApplicationError.VersionConflict));
        Assert.That(mapped?.InnerException, Is.SameAs(original));
    }

    [Test]
    public void OtherConcurrencyErrors_AreNotMapped()
    {
        using var context = CreateContext();
        var team = new Team(Guid.NewGuid(), "Команда", DateTimeOffset.UnixEpoch);

        Assert.That(DatabaseExceptionMapper.Map(new ConcurrencyError(context.Entry(team))), Is.Null);
        Assert.That(DatabaseExceptionMapper.Map(new DbUpdateConcurrencyException()), Is.Null);
    }

    [Test]
    public void CancellationAndUnrelatedErrors_AreNotMapped()
    {
        Assert.That(DatabaseExceptionMapper.Map(new OperationCanceledException()), Is.Null);
        Assert.That(DatabaseExceptionMapper.Map(new InvalidOperationException()), Is.Null);
    }

    private static PostgresException CreateError(string sqlState, string? constraint)
    {
        return new PostgresException("Database error", "ERROR", "ERROR", sqlState, constraintName: constraint);
    }

    private static ReminderServiceDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ReminderServiceDbContext>().UseNpgsql("Host=localhost").Options;
        return new ReminderServiceDbContext(options);
    }

    private sealed class ConcurrencyError(EntityEntry entry) : DbUpdateConcurrencyException
    {
        public override IReadOnlyList<EntityEntry> Entries { get; } = [entry];
    }
}

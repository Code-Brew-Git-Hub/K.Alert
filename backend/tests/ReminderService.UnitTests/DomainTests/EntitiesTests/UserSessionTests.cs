using FluentAssertions;
using ReminderService.Domain.Entities;

namespace ReminderService.UnitTests.DomainTests.EntitiesTests;

[TestFixture]
public class UserSessionTests
{
    private static readonly Guid SessionId =
        Guid.Parse("71939493-2daa-482d-b57c-a793f9b6794c");

    private static readonly Guid UserId =
        Guid.Parse("949df97e-a651-4ac5-85ab-d7706e9abb18");

    private static readonly DateTimeOffset CreatedAt =
        new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    private const string TokenHash = "test-token-hash";

    [Test]
    public void Constructor_ValidArguments_SavesProperties()
    {
        // Act
        var session = CreateSession();

        // Assert
        session.Id.Should().Be(SessionId);
        session.UserId.Should().Be(UserId);
        session.TokenHash.Should().Be(TokenHash);
        session.CreatedAt.Should().Be(CreatedAt);
        session.ExpiresAt.Should().Be(CreatedAt.AddDays(7));
        session.RevokedAt.Should().BeNull();
    }

    [Test]
    public void Constructor_EmptyId_ThrowsArgumentException()
    {
        // Act
        var action = () =>
            new UserSession(Guid.Empty, UserId, TokenHash, CreatedAt);

        // Assert
        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("id");
    }

    [Test]
    public void Constructor_EmptyUserId_ThrowsArgumentException()
    {
        // Act
        var action = () =>
            new UserSession(SessionId, Guid.Empty, TokenHash, CreatedAt);

        // Assert
        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("userId");
    }

    [TestCase(null,
        TestName = "Constructor_NullTokenHash_ThrowsArgumentException")]
    [TestCase("",
        TestName = "Constructor_EmptyTokenHash_ThrowsArgumentException")]
    [TestCase(" ",
        TestName = "Constructor_WhitespaceTokenHash_ThrowsArgumentException")]
    [TestCase("\t\n",
        TestName = "Constructor_ControlWhitespaceTokenHash_ThrowsArgumentException")]
    public void Constructor_EmptyTokenHash_ThrowsArgumentException(
        string? tokenHash)
    {
        // Act
        var action = () =>
            new UserSession(SessionId, UserId, tokenHash!, CreatedAt);

        // Assert
        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("tokenHash");
    }

    [Test]
    public void Constructor_TokenHashWithOuterSpaces_PreservesHash()
    {
        // Arrange
        const string tokenHash = "  test-token-hash  ";

        // Act
        var session = new UserSession(
            SessionId,
            UserId,
            tokenHash,
            CreatedAt);

        // Assert
        session.TokenHash.Should().Be(tokenHash);
    }

    [Test]
    public void Constructor_DateTooCloseToMaximum_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        var createdAt = DateTimeOffset.MaxValue.AddDays(-6);

        // Act
        var action = () =>
            new UserSession(SessionId, UserId, TokenHash, createdAt);

        // Assert
        action.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Test]
    public void IsActive_AtCreationTime_ReturnsTrue()
    {
        // Arrange
        var session = CreateSession();

        // Act
        var result = session.IsActive(CreatedAt);

        // Assert
        result.Should().BeTrue();
    }

    [Test]
    public void IsActive_BeforeExpiration_ReturnsTrue()
    {
        // Arrange
        var session = CreateSession();
        var now = session.ExpiresAt.AddTicks(-1);

        // Act
        var result = session.IsActive(now);

        // Assert
        result.Should().BeTrue();
    }

    [Test]
    public void IsActive_AtExpirationTime_ReturnsFalse()
    {
        // Arrange
        var session = CreateSession();

        // Act
        var result = session.IsActive(session.ExpiresAt);

        // Assert
        result.Should().BeFalse();
    }

    [Test]
    public void IsActive_AfterExpiration_ReturnsFalse()
    {
        // Arrange
        var session = CreateSession();

        // Act
        var result = session.IsActive(session.ExpiresAt.AddTicks(1));

        // Assert
        result.Should().BeFalse();
    }

    [Test]
    public void IsActive_BeforeCreation_ReturnsFalse()
    {
        // Arrange
        var session = CreateSession();

        // Act
        var result = session.IsActive(CreatedAt.AddTicks(-1));

        // Assert
        result.Should().BeFalse();
    }

    [Test]
    public void IsActive_RevokedSession_ReturnsFalse()
    {
        // Arrange
        var session = CreateSession();
        var revokedAt = CreatedAt.AddHours(1);
        session.Revoke(revokedAt);

        // Act
        var result = session.IsActive(revokedAt);

        // Assert
        result.Should().BeFalse();
    }

    [Test]
    public void IsActive_RepeatedChecks_DoNotExtendExpiration()
    {
        // Arrange
        var session = CreateSession();
        var expiresAt = session.ExpiresAt;

        // Act
        session.IsActive(CreatedAt.AddDays(1));
        session.IsActive(CreatedAt.AddDays(6));

        // Assert
        session.ExpiresAt.Should().Be(expiresAt);
    }

    [Test]
    public void Revoke_ActiveSession_SavesRevocationTime()
    {
        // Arrange
        var session = CreateSession();
        var revokedAt = CreatedAt.AddHours(1);

        // Act
        session.Revoke(revokedAt);

        // Assert
        session.RevokedAt.Should().Be(revokedAt);
        session.ExpiresAt.Should().Be(CreatedAt.AddDays(7));
    }

    [Test]
    public void Revoke_AtCreationTime_RevokesSession()
    {
        // Arrange
        var session = CreateSession();

        // Act
        session.Revoke(CreatedAt);

        // Assert
        session.RevokedAt.Should().Be(CreatedAt);
        session.IsActive(CreatedAt).Should().BeFalse();
    }

    [Test]
    public void Revoke_BeforeCreation_ThrowsAndPreservesState()
    {
        // Arrange
        var session = CreateSession();

        // Act
        var action = () => session.Revoke(CreatedAt.AddTicks(-1));

        // Assert
        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("revokedAt");

        session.RevokedAt.Should().BeNull();
        session.IsActive(CreatedAt).Should().BeTrue();
    }

    [Test]
    public void Revoke_AlreadyRevoked_PreservesOriginalTime()
    {
        // Arrange
        var session = CreateSession();
        var firstRevokedAt = CreatedAt.AddHours(1);
        session.Revoke(firstRevokedAt);

        // Act
        session.Revoke(firstRevokedAt.AddHours(1));

        // Assert
        session.RevokedAt.Should().Be(firstRevokedAt);
    }

    [Test]
    public void Revoke_ExpiredSession_SavesRevocationTime()
    {
        // Arrange
        var session = CreateSession();
        var revokedAt = session.ExpiresAt.AddHours(1);

        // Act
        session.Revoke(revokedAt);

        // Assert
        session.RevokedAt.Should().Be(revokedAt);
        session.IsActive(revokedAt).Should().BeFalse();
    }

    private static UserSession CreateSession()
    {
        return new UserSession(
            SessionId,
            UserId,
            TokenHash,
            CreatedAt);
    }
}

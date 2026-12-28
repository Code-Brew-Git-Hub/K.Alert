using FluentAssertions;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.UnitTests.DomainTests.EntitiesTests;

[TestFixture]
public class UserAccountTests
{
    private static readonly Guid UserId =
        Guid.Parse("949df97e-a651-4ac5-85ab-d7706e9abb18");

    private const string Email = "oleg@example.com";
    private const string PasswordHash = "test-password-hash";

    [Test]
    public void Constructor_ValidArguments_SavesProperties()
    {
        // Act
        var account = new UserAccount(UserId, Email, PasswordHash);

        // Assert
        account.UserId.Should().Be(UserId);
        account.Email.Should().Be(Email);
        account.PasswordHash.Should().Be(PasswordHash);
    }

    [Test]
    public void Constructor_EmptyUserId_ThrowsArgumentException()
    {
        // Act
        var action = () =>
            new UserAccount(Guid.Empty, Email, PasswordHash);

        // Assert
        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("userId");
    }

    [TestCase(null,
        TestName = "Constructor_NullEmail_ThrowsDomainValidationException")]
    [TestCase("",
        TestName = "Constructor_EmptyEmail_ThrowsDomainValidationException")]
    [TestCase(" ",
        TestName = "Constructor_WhitespaceEmail_ThrowsDomainValidationException")]
    [TestCase("\t\n",
        TestName = "Constructor_ControlWhitespaceEmail_ThrowsDomainValidationException")]
    public void Constructor_EmptyEmail_ThrowsDomainValidationException(string? email)
    {
        // Act
        Action action = () =>
            new UserAccount(UserId, email!, PasswordHash);

        // Assert
        action.Should()
            .Throw<DomainValidationException>().Which.Error.Should().Be(DomainValidationError.InvalidEmail);
    }

    [TestCase("not-an-email",
        TestName = "Constructor_EmailWithoutAt_ThrowsDomainValidationException")]
    [TestCase("oleg@",
        TestName = "Constructor_EmailWithoutDomain_ThrowsDomainValidationException")]
    [TestCase("@example.com",
        TestName = "Constructor_EmailWithoutLocalPart_ThrowsDomainValidationException")]
    [TestCase("Oleg <oleg@example.com>",
        TestName = "Constructor_EmailWithDisplayName_ThrowsDomainValidationException")]
    [TestCase("oleg@example.com,ivan@example.com",
        TestName = "Constructor_MultipleEmails_ThrowsDomainValidationException")]
    [TestCase("oleg@example.com;ivan@example.com",
        TestName = "Constructor_SemicolonSeparatedEmails_ThrowsDomainValidationException")]
    [TestCase("ol\neg@example.com",
        TestName = "Constructor_EmailWithLineBreak_ThrowsDomainValidationException")]
    public void Constructor_InvalidEmail_ThrowsDomainValidationException(string email)
    {
        // Act
        var action = () =>
            new UserAccount(UserId, email, PasswordHash);

        // Assert
        action.Should()
            .Throw<DomainValidationException>().Which.Error.Should().Be(DomainValidationError.InvalidEmail);
    }

    [TestCase("oleg@example.com",
        TestName = "Constructor_SimpleEmail_SavesEmail")]
    [TestCase("oleg.petrov@example.com",
        TestName = "Constructor_EmailWithDots_PreservesDots")]
    [TestCase("oleg+work@example.com",
        TestName = "Constructor_EmailWithPlus_PreservesPlusPart")]
    [TestCase("Oleg.Petrov+Work@Example.COM",
        TestName = "Constructor_MixedCaseEmail_PreservesCase")]
    public void Constructor_ValidEmail_SavesWithoutChanges(string email)
    {
        // Act
        var account = new UserAccount(UserId, email, PasswordHash);

        // Assert
        account.Email.Should().Be(email);
    }

    [TestCase("  oleg@example.com  ",
        TestName = "Constructor_EmailWithOuterSpaces_TrimsEmail")]
    [TestCase("\t oleg@example.com \r\n",
        TestName = "Constructor_EmailWithOuterWhitespace_TrimsEmail")]
    public void Constructor_EmailWithOuterWhitespace_TrimsEmail(string email)
    {
        // Act
        var account = new UserAccount(UserId, email, PasswordHash);

        // Assert
        account.Email.Should().Be(Email);
    }

    [Test]
    public void Constructor_EmailWith254Characters_SavesEmail()
    {
        // Arrange
        var email = CreateEmailWithLength(254);

        // Act
        var account = new UserAccount(UserId, email, PasswordHash);

        // Assert
        account.Email.Should().Be(email);
    }

    [Test]
    public void Constructor_EmailWith255Characters_ThrowsDomainValidationException()
    {
        // Arrange
        var email = CreateEmailWithLength(255);

        // Act
        var action = () =>
            new UserAccount(UserId, email, PasswordHash);

        // Assert
        action.Should()
            .Throw<DomainValidationException>().Which.Error.Should().Be(DomainValidationError.InvalidEmail);
    }

    [Test]
    public void Constructor_EmailWith254CharactersAndOuterSpaces_SavesTrimmedEmail()
    {
        // Arrange
        var email = CreateEmailWithLength(254);

        // Act
        var account = new UserAccount(
            UserId,
            $"  {email}  ",
            PasswordHash);

        // Assert
        account.Email.Should().Be(email);
    }

    [TestCase(null,
        TestName = "Constructor_NullPasswordHash_ThrowsArgumentException")]
    [TestCase("",
        TestName = "Constructor_EmptyPasswordHash_ThrowsArgumentException")]
    [TestCase(" ",
        TestName = "Constructor_WhitespacePasswordHash_ThrowsArgumentException")]
    [TestCase("\t\n",
        TestName = "Constructor_ControlWhitespacePasswordHash_ThrowsArgumentException")]
    public void Constructor_EmptyPasswordHash_ThrowsArgumentException(
        string? passwordHash)
    {
        // Act
        var action = () =>
            new UserAccount(UserId, Email, passwordHash!);

        // Assert
        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("passwordHash");
    }

    [Test]
    public void Constructor_PasswordHashWithOuterSpaces_PreservesHash()
    {
        // Arrange
        const string passwordHash = "  test-password-hash  ";

        // Act
        var account = new UserAccount(UserId, Email, passwordHash);

        // Assert
        account.PasswordHash.Should().Be(passwordHash);
    }

    private static string CreateEmailWithLength(int length)
    {
        // При length = 254:
        // локальная часть — 64 символа;
        // домен — метки длиной 63, 63, 57 и "com".
        var prefix =
            new string('a', 64) + "@"
                                + new string('b', 63) + "."
                                + new string('c', 63) + ".";

        const string suffix = ".com";

        return prefix
               + new string('d', length - prefix.Length - suffix.Length)
               + suffix;
    }
}

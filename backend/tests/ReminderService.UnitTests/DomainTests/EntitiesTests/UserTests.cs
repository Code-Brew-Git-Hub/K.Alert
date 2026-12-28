using FluentAssertions;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.UnitTests.DomainTests.EntitiesTests;

[TestFixture]
public class UserTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private const string DisplayName = "Oleg";

    private static readonly DateTimeOffset CreatedAt =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Test]
    public void Constructor_WithValidArguments_CreatesUser()
    {
        var user = new User(UserId, DisplayName, CreatedAt);

        user.Id.Should().Be(UserId);
        user.DisplayName.Should().Be(DisplayName);
        user.CreatedAt.Should().Be(CreatedAt);
    }

    [Test]
    public void Constructor_WithEmptyId_Throws()
    {
        Action action = () =>
            new User(Guid.Empty, DisplayName, CreatedAt);

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("id");
    }

    [TestCase(null, TestName = "Constructor_WithNullDisplayName_Throws")]
    [TestCase("", TestName = "Constructor_WithEmptyDisplayName_Throws")]
    [TestCase(" ", TestName = "Constructor_WithWhitespaceDisplayName_Throws")]
    [TestCase("\t\n", TestName = "Constructor_WithWhitespaceCharactersDisplayName_Throws")]
    public void Constructor_WithInvalidDisplayName_Throws(string? displayName)
    {
        Action action = () =>
            new User(UserId, displayName!, CreatedAt);

        action.Should()
            .Throw<DomainValidationException>().Which.Error.Should().Be(DomainValidationError.InvalidDisplayName);
    }

    [TestCase("Oleg", "Oleg")]
    [TestCase("Oleg ", "Oleg")]
    [TestCase("Oleg  ", "Oleg")]
    [TestCase(" Oleg", "Oleg")]
    [TestCase("  Oleg", "Oleg")]
    [TestCase(" Oleg ", "Oleg")]
    [TestCase("\tOleg\n", "Oleg")]
    [TestCase(" Oleg Petrov ", "Oleg Petrov")]
    public void Constructor_WithValidDisplayName_TrimsEdges(
        string displayName,
        string expectedDisplayName)
    {
        var user = new User(UserId, displayName, CreatedAt);

        user.DisplayName.Should().Be(expectedDisplayName);
    }

    [TestCase(null, TestName = "Rename_WithNullDisplayName_ThrowsAndPreservesName")]
    [TestCase("", TestName = "Rename_WithEmptyDisplayName_ThrowsAndPreservesName")]
    [TestCase(" ", TestName = "Rename_WithWhitespaceDisplayName_ThrowsAndPreservesName")]
    [TestCase("\t\n", TestName = "Rename_WithWhitespaceCharactersDisplayName_ThrowsAndPreservesName")]
    public void Rename_WithInvalidDisplayName_ThrowsAndPreservesName(
        string? newDisplayName)
    {
        var user = new User(UserId, DisplayName, CreatedAt);

        var action = () =>
            user.Rename(newDisplayName!);

        action.Should()
            .Throw<DomainValidationException>().Which.Error.Should().Be(DomainValidationError.InvalidDisplayName);

        user.DisplayName.Should().Be(DisplayName);
    }

    [TestCase(1, false)]
    [TestCase(100, false)]
    [TestCase(1, true)]
    [TestCase(100, true)]
    public void DisplayName_BoundaryLength_TrimsEdgesAndPreservesInnerSpaces(
        int length,
        bool rename)
    {
        var name = new string('я', length);
        var user = rename
            ? new User(UserId, DisplayName, CreatedAt)
            : new User(UserId, $"  {name}  ", CreatedAt);

        if (rename)
            user.Rename($"  {name}  ");

        user.DisplayName.Should().Be(name);
        user.Id.Should().Be(UserId);
        user.CreatedAt.Should().Be(CreatedAt);
    }

    [Test]
    public void DisplayName_TooLong_ThrowsAndPreservesUser()
    {
        var name = new string('я', 101);
        Action create = () => new User(UserId, name, CreatedAt);
        create.Should().Throw<DomainValidationException>().Which.Error.Should()
            .Be(DomainValidationError.InvalidDisplayName);

        var user = new User(UserId, DisplayName, CreatedAt);
        var rename = () => user.Rename(name);

        rename.Should().Throw<DomainValidationException>().Which.Error.Should()
            .Be(DomainValidationError.InvalidDisplayName);
        user.DisplayName.Should().Be(DisplayName);
        user.Id.Should().Be(UserId);
        user.CreatedAt.Should().Be(CreatedAt);
    }

    [TestCase("\n")]
    [TestCase("\r")]
    [TestCase("\r\n")]
    [TestCase("\t")]
    [TestCase("\0")]
    [TestCase("\u001b")]
    [TestCase("\u007f")]
    [TestCase("\u0085")]
    [TestCase("\u2028")]
    [TestCase("\u2029")]
    public void DisplayName_ControlCharacterOrLineBreak_ThrowsAndPreservesUser(string separator)
    {
        var name = $"Иван{separator}Петров";
        Action create = () => new User(UserId, name, CreatedAt);
        create.Should().Throw<DomainValidationException>().Which.Error.Should()
            .Be(DomainValidationError.InvalidDisplayName);

        var user = new User(UserId, DisplayName, CreatedAt);
        var rename = () => user.Rename(name);

        rename.Should().Throw<DomainValidationException>().Which.Error.Should()
            .Be(DomainValidationError.InvalidDisplayName);
        user.DisplayName.Should().Be(DisplayName);
    }

    [Test]
    public void DisplayName_PrintableUnicodeAndInternalSpaces_ArePreserved()
    {
        const string name = "Иван  Петров 👨‍💻";
        var user = new User(UserId, $"  {name}  ", CreatedAt);

        user.DisplayName.Should().Be(name);
        user.Rename($"  {name}  ");
        user.DisplayName.Should().Be(name);
    }

    [TestCase("Ivan", "Ivan")]
    [TestCase(" Ivan ", "Ivan")]
    [TestCase("  Ivan", "Ivan")]
    [TestCase("Ivan  ", "Ivan")]
    [TestCase("\tIvan\n", "Ivan")]
    [TestCase(" Ivan Petrov ", "Ivan Petrov")]
    [TestCase(DisplayName, DisplayName)]
    public void Rename_WithValidDisplayName_UpdatesOnlyName(
        string newDisplayName,
        string expectedDisplayName)
    {
        var user = new User(UserId, DisplayName, CreatedAt);

        user.Rename(newDisplayName);

        user.DisplayName.Should().Be(expectedDisplayName);
        user.Id.Should().Be(UserId);
        user.CreatedAt.Should().Be(CreatedAt);
    }
}

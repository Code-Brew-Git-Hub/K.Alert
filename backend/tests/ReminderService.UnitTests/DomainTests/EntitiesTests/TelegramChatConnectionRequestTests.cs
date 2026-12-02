using FluentAssertions;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.UnitTests.DomainTests.EntitiesTests;

[TestFixture]
public class TelegramChatConnectionRequestTests
{
    private static readonly Guid RequestId =
        Guid.Parse("71939493-2daa-482d-b57c-a793f9b6794c");

    private static readonly Guid TeamId =
        Guid.Parse("742cc23a-d8d1-4418-9b6a-115fd5778ead");

    private static readonly Guid UserId =
        Guid.Parse("949df97e-a651-4ac5-85ab-d7706e9abb18");

    private static readonly Guid ChannelId =
        Guid.Parse("8f3960d3-cf85-4da9-b8a0-c5e197be6454");

    private static readonly Guid AnotherChannelId =
        Guid.Parse("b5b95cd0-de78-4d4a-a362-4cf26b50ae60");

    private static readonly DateTimeOffset CreatedAt =
        new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    private const string TokenHash = "test-token-hash";
    private const long ChatId = -1001234567890;
    private const string ChatTitle = "Команда разработки";

    [Test]
    public void Constructor_ValidArguments_SavesInitialState()
    {
        var request = CreateRequest();

        request.Id.Should().Be(RequestId);
        request.TeamId.Should().Be(TeamId);
        request.CreatedByUserId.Should().Be(UserId);
        request.TokenHash.Should().Be(TokenHash);
        request.CreatedAt.Should().Be(CreatedAt);
        request.ExpiresAt.Should().Be(CreatedAt.AddMinutes(15));

        request.ChatId.Should().BeNull();
        request.ChatTitle.Should().BeNull();
        request.CompletedAt.Should().BeNull();
        request.ChannelId.Should().BeNull();
    }

    [TestCase("id",
        TestName = "Constructor_EmptyId_ThrowsArgumentException")]
    [TestCase("teamId",
        TestName = "Constructor_EmptyTeamId_ThrowsArgumentException")]
    [TestCase("createdByUserId",
        TestName = "Constructor_EmptyCreatedByUserId_ThrowsArgumentException")]
    public void Constructor_EmptyId_ThrowsArgumentException(
        string parameterName)
    {
        var id = parameterName == "id" ? Guid.Empty : RequestId;
        var teamId = parameterName == "teamId" ? Guid.Empty : TeamId;
        var userId = parameterName == "createdByUserId"
            ? Guid.Empty
            : UserId;

        var action = () => new TelegramChatConnectionRequest(
            id,
            teamId,
            userId,
            TokenHash,
            CreatedAt);

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName(parameterName);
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
        var action = () => new TelegramChatConnectionRequest(
            RequestId,
            TeamId,
            UserId,
            tokenHash!,
            CreatedAt);

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("tokenHash");
    }

    [Test]
    public void Constructor_TokenHashWithOuterSpaces_PreservesHash()
    {
        const string tokenHash = "  test-token-hash  ";

        var request = new TelegramChatConnectionRequest(
            RequestId,
            TeamId,
            UserId,
            tokenHash,
            CreatedAt);

        request.TokenHash.Should().Be(tokenHash);
    }

    [Test]
    public void Constructor_DateTooCloseToMaximum_ThrowsArgumentOutOfRangeException()
    {
        var createdAt = DateTimeOffset.MaxValue.AddMinutes(-14);

        var action = () => new TelegramChatConnectionRequest(
            RequestId,
            TeamId,
            UserId,
            TokenHash,
            createdAt);

        action.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Test]
    public void SelectChat_ActiveRequest_SavesChat()
    {
        var request = CreateRequest();

        request.SelectChat(ChatId, ChatTitle, CreatedAt);

        request.ChatId.Should().Be(ChatId);
        request.ChatTitle.Should().Be(ChatTitle);
        request.CompletedAt.Should().BeNull();
        request.ChannelId.Should().BeNull();
    }

    [Test]
    public void SelectChat_TitleWithOuterSpaces_PreservesTitle()
    {
        var request = CreateRequest();
        const string title = "  Команда разработки  ";

        request.SelectChat(ChatId, title, CreatedAt);

        request.ChatTitle.Should().Be(title);
    }

    [TestCase(0L,
        TestName = "SelectChat_ZeroChatId_ThrowsArgumentOutOfRangeException")]
    [TestCase(123L,
        TestName = "SelectChat_PositiveChatId_ThrowsArgumentOutOfRangeException")]
    public void SelectChat_InvalidChatId_ThrowsAndPreservesState(long chatId)
    {
        var request = CreateRequest();

        var action = () =>
            request.SelectChat(chatId, ChatTitle, CreatedAt);

        action.Should()
            .Throw<ArgumentOutOfRangeException>()
            .WithParameterName("chatId");

        request.ChatId.Should().BeNull();
        request.ChatTitle.Should().BeNull();
    }

    [TestCase(null,
        TestName = "SelectChat_NullTitle_ThrowsArgumentException")]
    [TestCase("",
        TestName = "SelectChat_EmptyTitle_ThrowsArgumentException")]
    [TestCase(" ",
        TestName = "SelectChat_WhitespaceTitle_ThrowsArgumentException")]
    [TestCase("\t\n",
        TestName = "SelectChat_ControlWhitespaceTitle_ThrowsArgumentException")]
    public void SelectChat_EmptyTitle_ThrowsAndPreservesState(string? title)
    {
        var request = CreateRequest();

        var action = () =>
            request.SelectChat(ChatId, title!, CreatedAt);

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("chatTitle");

        request.ChatId.Should().BeNull();
        request.ChatTitle.Should().BeNull();
    }

    [Test]
    public void SelectChat_BeforeCreation_ThrowsAndPreservesState()
    {
        var request = CreateRequest();

        var action = () => request.SelectChat(
            ChatId,
            ChatTitle,
            CreatedAt.AddTicks(-1));

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("now");

        request.ChatId.Should().BeNull();
        request.ChatTitle.Should().BeNull();
    }

    [Test]
    public void SelectChat_ImmediatelyBeforeExpiration_SavesChat()
    {
        var request = CreateRequest();

        request.SelectChat(
            ChatId,
            ChatTitle,
            request.ExpiresAt.AddTicks(-1));

        request.ChatId.Should().Be(ChatId);
        request.ChatTitle.Should().Be(ChatTitle);
    }

    [TestCase(0,
        TestName = "SelectChat_AtExpiration_DoesNotSaveChat")]
    [TestCase(1,
        TestName = "SelectChat_AfterExpiration_DoesNotSaveChat")]
    public void SelectChat_ExpiredRequest_DoesNotSaveChat(
        int secondsAfterExpiration)
    {
        var request = CreateRequest();

        request.SelectChat(
            ChatId,
            ChatTitle,
            request.ExpiresAt.AddSeconds(secondsAfterExpiration));

        request.ChatId.Should().BeNull();
        request.ChatTitle.Should().BeNull();
    }

    [Test]
    public void SelectChat_RepeatedEvent_PreservesOriginalSelection()
    {
        var request = CreateRequest();
        request.SelectChat(ChatId, ChatTitle, CreatedAt);

        request.SelectChat(
            ChatId,
            "Новое название группы",
            CreatedAt.AddMinutes(1));

        request.ChatId.Should().Be(ChatId);
        request.ChatTitle.Should().Be(ChatTitle);
    }

    [Test]
    public void SelectChat_AnotherGroup_PreservesOriginalSelection()
    {
        var request = CreateRequest();
        request.SelectChat(ChatId, ChatTitle, CreatedAt);

        request.SelectChat(
            -1009876543210,
            "Другая группа",
            CreatedAt.AddMinutes(1));

        request.ChatId.Should().Be(ChatId);
        request.ChatTitle.Should().Be(ChatTitle);
    }

    [Test]
    public void SelectChat_CompletedRequest_PreservesState()
    {
        var request = CreateRequestWithSelectedChat();
        var completedAt = CreatedAt.AddMinutes(1);
        request.Complete(ChannelId, completedAt);

        request.SelectChat(
            -1009876543210,
            "Другая группа",
            CreatedAt.AddMinutes(2));

        request.ChatId.Should().Be(ChatId);
        request.ChatTitle.Should().Be(ChatTitle);
        request.ChannelId.Should().Be(ChannelId);
        request.CompletedAt.Should().Be(completedAt);
    }

    [Test]
    public void Complete_SelectedChat_SavesCompletion()
    {
        var request = CreateRequestWithSelectedChat();
        var completedAt = CreatedAt.AddMinutes(1);

        request.Complete(ChannelId, completedAt);

        request.ChannelId.Should().Be(ChannelId);
        request.CompletedAt.Should().Be(completedAt);
        request.ChatId.Should().Be(ChatId);
        request.ChatTitle.Should().Be(ChatTitle);
    }

    [Test]
    public void Complete_ImmediatelyBeforeExpiration_CompletesRequest()
    {
        var request = CreateRequestWithSelectedChat();
        var completedAt = request.ExpiresAt.AddTicks(-1);

        request.Complete(ChannelId, completedAt);

        request.ChannelId.Should().Be(ChannelId);
        request.CompletedAt.Should().Be(completedAt);
    }

    [Test]
    public void Complete_EmptyChannelId_ThrowsAndPreservesState()
    {
        var request = CreateRequestWithSelectedChat();

        var action = () =>
            request.Complete(Guid.Empty, CreatedAt.AddMinutes(1));

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("channelId");

        request.ChannelId.Should().BeNull();
        request.CompletedAt.Should().BeNull();
    }

    [Test]
    public void Complete_BeforeCreation_ThrowsAndPreservesState()
    {
        var request = CreateRequestWithSelectedChat();

        var action = () =>
            request.Complete(ChannelId, CreatedAt.AddTicks(-1));

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("completedAt");

        request.ChannelId.Should().BeNull();
        request.CompletedAt.Should().BeNull();
    }

    [Test]
    public void Complete_WithoutSelectedChat_ThrowsAndPreservesState()
    {
        var request = CreateRequest();

        var action = () =>
            request.Complete(ChannelId, CreatedAt.AddMinutes(1));

        action.Should().Throw<DomainException>()
            .Which.Error.Should().Be(DomainError.ChatNotSelected);

        request.ChannelId.Should().BeNull();
        request.CompletedAt.Should().BeNull();
    }

    [TestCase(0,
        TestName = "Complete_AtExpiration_ThrowsConnectionRequestExpired")]
    [TestCase(1,
        TestName = "Complete_AfterExpiration_ThrowsConnectionRequestExpired")]
    public void Complete_ExpiredRequest_ThrowsAndPreservesState(
        int secondsAfterExpiration)
    {
        var request = CreateRequestWithSelectedChat();

        var action = () => request.Complete(
            ChannelId,
            request.ExpiresAt.AddSeconds(secondsAfterExpiration));

        action.Should().Throw<DomainException>()
            .Which.Error.Should().Be(DomainError.ConnectionRequestExpired);

        request.ChannelId.Should().BeNull();
        request.CompletedAt.Should().BeNull();
        request.ChatId.Should().Be(ChatId);
    }

    [TestCase(2,
        TestName = "Complete_RepeatedBeforeExpiration_PreservesOriginalCompletion")]
    [TestCase(16,
        TestName = "Complete_RepeatedAfterExpiration_PreservesOriginalCompletion")]
    public void Complete_SameChannel_PreservesOriginalCompletion(
        int minutesAfterCreation)
    {
        var request = CreateRequestWithSelectedChat();
        var completedAt = CreatedAt.AddMinutes(1);
        request.Complete(ChannelId, completedAt);

        request.Complete(
            ChannelId,
            CreatedAt.AddMinutes(minutesAfterCreation));

        request.ChannelId.Should().Be(ChannelId);
        request.CompletedAt.Should().Be(completedAt);
    }

    [Test]
    public void Complete_AnotherChannel_ThrowsAndPreservesOriginalCompletion()
    {
        var request = CreateRequestWithSelectedChat();
        var completedAt = CreatedAt.AddMinutes(1);
        request.Complete(ChannelId, completedAt);

        var action = () => request.Complete(
            AnotherChannelId,
            CreatedAt.AddMinutes(2));

        action.Should().Throw<DomainException>()
            .Which.Error.Should().Be(DomainError.ConnectionRequestAlreadyCompleted);

        request.ChannelId.Should().Be(ChannelId);
        request.CompletedAt.Should().Be(completedAt);
    }

    private static TelegramChatConnectionRequest CreateRequest()
    {
        return new TelegramChatConnectionRequest(
            RequestId,
            TeamId,
            UserId,
            TokenHash,
            CreatedAt);
    }

    private static TelegramChatConnectionRequest CreateRequestWithSelectedChat()
    {
        var request = CreateRequest();
        request.SelectChat(ChatId, ChatTitle, CreatedAt);

        return request;
    }
}

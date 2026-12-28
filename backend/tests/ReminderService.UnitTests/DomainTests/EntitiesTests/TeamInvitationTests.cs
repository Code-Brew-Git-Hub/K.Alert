using FluentAssertions;
using ReminderService.Domain.Entities;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.UnitTests.DomainTests.EntitiesTests;

[TestFixture]
public class TeamInvitationTests
{
    private static readonly DateTimeOffset CreatedAt =
        new(2026, 11, 5, 10, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset ExpiresAt = CreatedAt.AddDays(7);

    [Test]
    public void Constructor_ValidArguments_CreatesUnusedInvitation()
    {
        var id = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var createdByUserId = Guid.NewGuid();
        const string tokenHash = "token-hash";

        var invitation = new TeamInvitation(
            id,
            teamId,
            tokenHash,
            createdByUserId,
            CreatedAt);

        invitation.Id.Should().Be(id);
        invitation.TeamId.Should().Be(teamId);
        invitation.TokenHash.Should().Be(tokenHash);
        invitation.CreatedByUserId.Should().Be(createdByUserId);
        invitation.CreatedAt.Should().Be(CreatedAt);
        invitation.ExpiresAt.Should().Be(ExpiresAt);

        invitation.AcceptedByUserId.Should().BeNull();
        invitation.AcceptedAt.Should().BeNull();
        invitation.RevokedAt.Should().BeNull();
    }

    [TestCase("id", TestName = "Constructor_EmptyId_Throws")]
    [TestCase("teamId", TestName = "Constructor_EmptyTeamId_Throws")]
    [TestCase("createdByUserId", TestName = "Constructor_EmptyAuthorId_Throws")]
    public void Constructor_EmptyIdentifier_Throws(string parameterName)
    {
        var action = () => new TeamInvitation(
            parameterName == "id" ? Guid.Empty : Guid.NewGuid(),
            parameterName == "teamId" ? Guid.Empty : Guid.NewGuid(),
            "token-hash",
            parameterName == "createdByUserId" ? Guid.Empty : Guid.NewGuid(),
            CreatedAt);

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName(parameterName);
    }

    [TestCase(null, TestName = "Constructor_NullTokenHash_Throws")]
    [TestCase("", TestName = "Constructor_EmptyTokenHash_Throws")]
    [TestCase("   ", TestName = "Constructor_WhitespaceTokenHash_Throws")]
    public void Constructor_InvalidTokenHash_Throws(string? tokenHash)
    {
        var action = () => new TeamInvitation(
            Guid.NewGuid(),
            Guid.NewGuid(),
            tokenHash!,
            Guid.NewGuid(),
            CreatedAt);

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("tokenHash");
    }

    [Test]
    public void Constructor_TokenHashWithSpaces_PreservesOriginalValue()
    {
        const string tokenHash = " token-hash ";

        var invitation = new TeamInvitation(
            Guid.NewGuid(),
            Guid.NewGuid(),
            tokenHash,
            Guid.NewGuid(),
            CreatedAt);

        invitation.TokenHash.Should().Be(tokenHash);
    }

    [Test]
    public void Constructor_DateTooCloseToMaximum_ThrowsArgumentOutOfRangeException()
    {
        Action action = () => new TeamInvitation(
            Guid.NewGuid(), Guid.NewGuid(), "token-hash", Guid.NewGuid(),
            DateTimeOffset.MaxValue.AddDays(-6));

        action.Should().Throw<ArgumentOutOfRangeException>();
    }

    [TestCase(0, TestName = "Accept_AtCreationTime_Succeeds")]
    [TestCase(1, TestName = "Accept_AfterCreationTime_Succeeds")]
    public void Accept_ValidArguments_SetsUserAndDate(int offsetHours)
    {
        var invitation = CreateInvitation();
        var userId = Guid.NewGuid();
        var acceptedAt = CreatedAt.AddHours(offsetHours);

        invitation.Accept(userId, acceptedAt);

        invitation.AcceptedByUserId.Should().Be(userId);
        invitation.AcceptedAt.Should().Be(acceptedAt);
        invitation.RevokedAt.Should().BeNull();
    }

    [Test]
    public void Accept_EmptyUserId_ThrowsAndPreservesState()
    {
        var invitation = CreateInvitation();
        var before = Snapshot(invitation);

        var action = () =>
            invitation.Accept(Guid.Empty, CreatedAt.AddHours(1));

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("userId");

        Snapshot(invitation).Should().Be(before);
    }

    [Test]
    public void Accept_DateBeforeCreation_ThrowsAndPreservesState()
    {
        var invitation = CreateInvitation();
        var before = Snapshot(invitation);

        var action = () =>
            invitation.Accept(Guid.NewGuid(), CreatedAt.AddTicks(-1));

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("acceptedAt");

        Snapshot(invitation).Should().Be(before);
    }

    [Test]
    public void Accept_ImmediatelyBeforeExpiration_Succeeds()
    {
        var invitation = CreateInvitation();
        var userId = Guid.NewGuid();
        var acceptedAt = ExpiresAt.AddTicks(-1)
            .ToOffset(TimeSpan.FromHours(5));

        invitation.Accept(userId, acceptedAt);

        invitation.AcceptedByUserId.Should().Be(userId);
        invitation.AcceptedAt.Should().Be(acceptedAt);
    }

    [TestCase(0, TestName = "Accept_AtExpiration_Throws")]
    [TestCase(1, TestName = "Accept_AfterExpiration_Throws")]
    public void Accept_ExpiredInvitation_ThrowsAndPreservesState(
        int offsetSeconds)
    {
        var invitation = CreateInvitation();
        var before = Snapshot(invitation);

        var acceptedAt = ExpiresAt.AddSeconds(offsetSeconds)
            .ToOffset(TimeSpan.FromHours(-5));

        var action = () => invitation.Accept(Guid.NewGuid(), acceptedAt);

        action.Should().Throw<DomainRuleException>()
            .Which.Error.Should().Be(DomainError.InvitationExpired);

        Snapshot(invitation).Should().Be(before);
    }

    [Test]
    public void Accept_AlreadyAccepted_ThrowsAndPreservesOriginalAcceptance()
    {
        var invitation = CreateInvitation();
        invitation.Accept(Guid.NewGuid(), CreatedAt.AddHours(1));
        var before = Snapshot(invitation);

        var action = () =>
            invitation.Accept(Guid.NewGuid(), CreatedAt.AddHours(2));

        action.Should().Throw<DomainRuleException>()
            .Which.Error.Should().Be(DomainError.InvitationAlreadyAccepted);

        Snapshot(invitation).Should().Be(before);
    }

    [Test]
    public void Accept_RevokedInvitation_ThrowsAndPreservesState()
    {
        var invitation = CreateInvitation();
        invitation.Revoke(CreatedAt.AddHours(1));
        var before = Snapshot(invitation);

        var action = () =>
            invitation.Accept(Guid.NewGuid(), CreatedAt.AddHours(2));

        action.Should().Throw<DomainRuleException>()
            .Which.Error.Should().Be(DomainError.InvitationRevoked);

        Snapshot(invitation).Should().Be(before);
    }

    [TestCase(0, TestName = "Revoke_AtCreationTime_Succeeds")]
    [TestCase(1, TestName = "Revoke_BeforeExpiration_Succeeds")]
    public void Revoke_UnusedInvitation_SetsRevocationDate(int offsetHours)
    {
        var invitation = CreateInvitation();
        var revokedAt = CreatedAt.AddHours(offsetHours);

        invitation.Revoke(revokedAt);

        invitation.RevokedAt.Should().Be(revokedAt);
        invitation.AcceptedByUserId.Should().BeNull();
        invitation.AcceptedAt.Should().BeNull();
    }

    [Test]
    public void Revoke_DateBeforeCreation_ThrowsAndPreservesState()
    {
        var invitation = CreateInvitation();
        var before = Snapshot(invitation);

        var action = () => invitation.Revoke(CreatedAt.AddTicks(-1));

        action.Should()
            .Throw<ArgumentException>()
            .WithParameterName("revokedAt");

        Snapshot(invitation).Should().Be(before);
    }

    [Test]
    public void Revoke_AlreadyRevoked_PreservesOriginalRevocation()
    {
        var invitation = CreateInvitation();
        invitation.Revoke(CreatedAt.AddHours(1));
        var before = Snapshot(invitation);

        invitation.Revoke(CreatedAt.AddHours(2));

        Snapshot(invitation).Should().Be(before);
    }

    [Test]
    public void Revoke_AcceptedInvitation_ThrowsAndPreservesState()
    {
        var invitation = CreateInvitation();
        invitation.Accept(Guid.NewGuid(), CreatedAt.AddHours(1));
        var before = Snapshot(invitation);

        var action = () => invitation.Revoke(CreatedAt.AddHours(2));

        action.Should().Throw<DomainRuleException>()
            .Which.Error.Should().Be(DomainError.InvitationAlreadyAccepted);

        Snapshot(invitation).Should().Be(before);
    }

    [TestCase(0)]
    [TestCase(1)]
    public void Revoke_ExpiredInvitation_DoesNotChangeState(int secondsAfterExpiration)
    {
        var invitation = CreateInvitation();
        var before = Snapshot(invitation);

        invitation.Revoke(ExpiresAt.AddSeconds(secondsAfterExpiration));

        Snapshot(invitation).Should().Be(before);
        invitation.ExpiresAt.Should().Be(ExpiresAt);
    }

    [Test]
    public void Revoke_ImmediatelyBeforeExpiration_SavesRevocation()
    {
        var invitation = CreateInvitation();
        var revokedAt = ExpiresAt.AddTicks(-1);

        invitation.Revoke(revokedAt);

        invitation.RevokedAt.Should().Be(revokedAt);
    }

    [Test]
    public void Revoke_PreviouslyRevokedAfterExpiration_PreservesOriginalDate()
    {
        var invitation = CreateInvitation();
        var revokedAt = CreatedAt.AddHours(1);
        invitation.Revoke(revokedAt);
        var before = Snapshot(invitation);

        invitation.Revoke(ExpiresAt.AddDays(1));

        Snapshot(invitation).Should().Be(before);
    }

    [Test]
    public void Revoke_AcceptedInvitationAfterExpiration_StillRejectsRevocation()
    {
        var invitation = CreateInvitation();
        invitation.Accept(Guid.NewGuid(), CreatedAt);
        var before = Snapshot(invitation);

        var action = () => invitation.Revoke(ExpiresAt.AddDays(1));

        action.Should().Throw<DomainRuleException>()
            .Which.Error.Should().Be(DomainError.InvitationAlreadyAccepted);
        Snapshot(invitation).Should().Be(before);
    }

    [Test]
    public void Accept_AlreadyAcceptedBySameUser_DoesNotBypassMembershipCheck()
    {
        var invitation = CreateInvitation();
        var userId = Guid.NewGuid();
        invitation.Accept(userId, CreatedAt);
        var before = Snapshot(invitation);

        // Повторное принятие с проверкой текущего участия обрабатывает Application.
        var action = () => invitation.Accept(userId, CreatedAt.AddHours(1));

        action.Should().Throw<DomainRuleException>()
            .Which.Error.Should().Be(DomainError.InvitationAlreadyAccepted);
        Snapshot(invitation).Should().Be(before);
    }

    [Test]
    public void Constructor_CreationWithOffset_ExpiresAfterExactlySevenDays()
    {
        var createdAt = CreatedAt.ToOffset(TimeSpan.FromHours(5));
        var invitation = new TeamInvitation(
            Guid.NewGuid(), Guid.NewGuid(), "token-hash", Guid.NewGuid(), createdAt);

        (invitation.ExpiresAt - invitation.CreatedAt).Should().Be(TimeSpan.FromDays(7));
        invitation.ExpiresAt.Should().Be(ExpiresAt);
    }

    private static TeamInvitation CreateInvitation()
    {
        return new TeamInvitation(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "token-hash",
            Guid.NewGuid(),
            CreatedAt);
    }

    private static InvitationState Snapshot(TeamInvitation invitation)
    {
        return new InvitationState(
            invitation.AcceptedByUserId,
            invitation.AcceptedAt,
            invitation.RevokedAt);
    }

    private sealed record InvitationState(
        Guid? AcceptedByUserId,
        DateTimeOffset? AcceptedAt,
        DateTimeOffset? RevokedAt);
}

using System.Buffers.Text;
using ReminderService.Application.Abstractions.Persistence;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Application.Auth;
using ReminderService.Application.Errors;
using ReminderService.Domain.Entities;

namespace ReminderService.UnitTests.ApplicationTests.AuthTests;

public class AuthScenariosTests
{
    [Test]
    public async Task Login_ReplacesBrowserSession_AndLogoutLeavesOtherDevicesSignedIn()
    {
        var fixture = new Fixture();
        var original = await fixture.Register.ExecuteAsync("  Дмитрий  ", " Name+work@Example.com ", "  Пароль 123  ");
        var otherDevice = await fixture.Login.ExecuteAsync("name+work@example.com", "Пароль 123");
        var replacement =
            await fixture.Login.ExecuteAsync(" NAME+work@example.com ", " Пароль 123 ", original.SessionToken);

        Assert.That(replacement.User,
            Is.EqualTo(new UserDetails(original.User.Id, "Дмитрий", "Name+work@Example.com")));
        Assert.That(replacement.ExpiresAt, Is.EqualTo(fixture.Now.AddDays(7)));
        AssertError(() => fixture.Me.ExecuteAsync(original.SessionToken), ApplicationError.Unauthorized);
        Assert.That(await fixture.Me.ExecuteAsync(replacement.SessionToken), Is.EqualTo(original.User));

        await fixture.Logout.ExecuteAsync(replacement.SessionToken);
        await fixture.Logout.ExecuteAsync(replacement.SessionToken);
        AssertError(() => fixture.Me.ExecuteAsync(replacement.SessionToken), ApplicationError.Unauthorized);
        Assert.That(await fixture.Me.ExecuteAsync(otherDevice.SessionToken), Is.EqualTo(original.User));
    }

    [Test]
    public async Task ConflictingRegistrationAtCommit_DoesNotRevokeExistingBrowserSession()
    {
        var fixture = new Fixture();
        var original = await fixture.Register.ExecuteAsync("Первый", "name@example.com", "password");
        AssertError(
            () => fixture.Register.ExecuteAsync("Второй", "NAME@example.com", "password", original.SessionToken),
            ApplicationError.EmailAlreadyExists);
        Assert.That(await fixture.Me.ExecuteAsync(original.SessionToken), Is.EqualTo(original.User));
        Assert.That(fixture.SessionCount, Is.EqualTo(1));
    }

    [Test]
    public async Task FailedLogin_UsesSameErrorForUnknownEmailAndWrongPassword_AndKeepsCurrentSession()
    {
        var fixture = new Fixture();
        var original = await fixture.Register.ExecuteAsync("Дмитрий", "name@example.com", "password");
        var wrongPassword = AssertError(
            () => fixture.Login.ExecuteAsync("name@example.com", "wrong-pass", original.SessionToken),
            ApplicationError.InvalidCredentials);
        var unknownEmail = AssertError(
            () => fixture.Login.ExecuteAsync("other@example.com", "password", original.SessionToken),
            ApplicationError.InvalidCredentials);
        Assert.That(unknownEmail.Message, Is.EqualTo(wrongPassword.Message));
        Assert.That(fixture.DummyVerifications, Is.EqualTo(1));
        Assert.That(await fixture.Me.ExecuteAsync(original.SessionToken), Is.EqualTo(original.User));
    }

    [Test]
    public async Task ExpirationBoundary_RejectsAccess_AndLogoutSucceeds()
    {
        var fixture = new Fixture();
        var session = await fixture.Register.ExecuteAsync("Дмитрий", "name@example.com", "password");
        fixture.Now = session.ExpiresAt;
        AssertError(() => fixture.Me.ExecuteAsync(session.SessionToken), ApplicationError.Unauthorized);
        await fixture.Logout.ExecuteAsync(session.SessionToken);
        await fixture.Logout.ExecuteAsync("malformed");
        await fixture.Logout.ExecuteAsync(null);
        Assert.That(fixture.ActiveSessionRecord.RevokedAt, Is.Null);
    }

    private static ApplicationErrorException AssertError(Func<Task> action, ApplicationError expected)
    {
        var error = Assert.ThrowsAsync<ApplicationErrorException>(async () => await action())!;
        Assert.That(error.Error, Is.EqualTo(expected));
        return error;
    }

    private sealed class Fixture : TimeProvider, IUserAuthStore, IUserSessionRepository, ITransactionRunner,
        ISecretTokenService, IPasswordHasher
    {
        private readonly UserSessionService sessionService;
        private List<UserSession> sessions = [];
        private int tokenIndex;
        private List<UserCredentials> users = [];
        private List<UserSession>? workingSessions;
        private List<UserCredentials>? workingUsers;

        public Fixture()
        {
            sessionService = new UserSessionService(this, this, this);
        }

        public DateTimeOffset Now { get; set; } = new(2026, 12, 5, 0, 0, 0, TimeSpan.Zero);

        public int SessionCount => sessions.Count;
        public UserSession ActiveSessionRecord => sessions.Single();
        public int DummyVerifications { get; private set; }

        public RegisterUser Register => new(this, this, sessionService, this, this);
        public SignIn Login => new(this, this, sessionService, this);
        public SignOut Logout => new(sessionService, this);
        public GetCurrentUser Me => new(this, this, this, this, this);

        public string Hash(string password)
        {
            return "password-hash:" + password;
        }

        public bool Verify(string password, string? passwordHash)
        {
            if (passwordHash is null)
                DummyVerifications++;
            return Hash(password) == passwordHash;
        }

        public string GenerateToken()
        {
            var bytes = new byte[SecretTokenFormat.ByteLength];
            BitConverter.TryWriteBytes(bytes, tokenIndex++);
            return Base64Url.EncodeToString(bytes);
        }

        public string HashToken(string token)
        {
            return "token-hash:" + token;
        }

        public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
        {
            workingUsers = [.. users];
            workingSessions = sessions.Select(Clone).ToList();
            try
            {
                var result = await action(ct);
                if (workingUsers.Select(x => x.User.Email).Distinct(StringComparer.OrdinalIgnoreCase).Count() !=
                    workingUsers.Count)
                    throw new ApplicationErrorException(ApplicationError.EmailAlreadyExists, "Email уже занят.");

                users = workingUsers;
                sessions = workingSessions;
                return result;
            }
            finally
            {
                workingUsers = null;
                workingSessions = null;
            }
        }

        public Task AddAsync(User user, UserAccount account, CancellationToken ct)
        {
            workingUsers!.Add(new UserCredentials(new UserDetails(user.Id, user.DisplayName, account.Email),
                account.PasswordHash));
            return Task.CompletedTask;
        }

        public Task<UserCredentials?> FindCredentialsAsync(string email, CancellationToken ct)
        {
            return Task.FromResult(workingUsers!.SingleOrDefault(x =>
                x.User.Email.Equals(email, StringComparison.OrdinalIgnoreCase)));
        }

        public Task<UserDetails?> GetProfileAsync(Guid userId, CancellationToken ct)
        {
            return Task.FromResult(workingUsers!.SingleOrDefault(x => x.User.Id == userId)?.User);
        }

        public Task AddAsync(UserSession session, CancellationToken ct)
        {
            workingSessions!.Add(session);
            return Task.CompletedTask;
        }

        public Task<UserSession?> FindByTokenHashAsync(string tokenHash, CancellationToken ct)
        {
            return Task.FromResult(workingSessions!.SingleOrDefault(x => x.TokenHash == tokenHash));
        }

        public Task<UserSession?> FindByTokenHashForUpdateAsync(string tokenHash, CancellationToken ct)
        {
            return FindByTokenHashAsync(tokenHash, ct);
        }

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }

        private static UserSession Clone(UserSession session)
        {
            var clone = new UserSession(session.Id, session.UserId, session.TokenHash, session.CreatedAt);
            if (session.RevokedAt is { } revokedAt)
                clone.Revoke(revokedAt);
            return clone;
        }
    }
}

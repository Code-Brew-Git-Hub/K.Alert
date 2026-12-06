using System.Text.Json.Serialization;

namespace ReminderService.Application.Auth;

public sealed record UserDetails(Guid Id, string DisplayName, string Email);

// API выдаёт SessionToken через cookie и сериализует только User.
public sealed class AuthenticatedUser(UserDetails user, string sessionToken, DateTimeOffset expiresAt)
{
    public UserDetails User { get; } = user;
    [JsonIgnore]
    public string SessionToken { get; } = sessionToken;
    public DateTimeOffset ExpiresAt { get; } = expiresAt;
}

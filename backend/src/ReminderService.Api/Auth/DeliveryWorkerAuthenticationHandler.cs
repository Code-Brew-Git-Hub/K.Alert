using System.Buffers.Text;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using ReminderService.Api.Http;

namespace ReminderService.Api.Auth;

internal sealed class DeliveryWorkerOnlyAttribute : AuthorizeAttribute
{
    public DeliveryWorkerOnlyAttribute()
    {
        AuthenticationSchemes = DeliveryWorkerAuthenticationHandler.SchemeName;
    }
}

internal sealed class DeliveryWorkerAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IConfiguration configuration) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "DeliveryWorker";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization;
        if (!Request.IsHttps || header.Count != 1 ||
            !AuthenticationHeaderValue.TryParse(header[0], out var authorization)
            || !authorization.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
            || authorization.Parameter is not { Length: 43 } token
            || token.Contains('=') || !Base64Url.IsValid(token))
            return Task.FromResult(AuthenticateResult.NoResult());

        var bytes = Encoding.ASCII.GetBytes(token);
        var current = Matches(configuration["DeliveryWorker:ServiceKey"], bytes);
        var previous = Matches(configuration["DeliveryWorker:PreviousServiceKey"], bytes);
        if (!current && !previous)
            return Task.FromResult(AuthenticateResult.NoResult());

        var principal = new ClaimsPrincipal(new ClaimsIdentity(SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = "Bearer";
        return ApiResponse.WriteErrorAsync(Context, ApiResponse.Error(Context, StatusCodes.Status401Unauthorized,
            "unauthorized", "Необходима служебная авторизация"));
    }

    private static bool Matches(string? expected, byte[] supplied)
    {
        return expected is { Length: 43 } &&
               CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), supplied);
    }
}

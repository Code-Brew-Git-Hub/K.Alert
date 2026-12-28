using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using ReminderService.Api.Http;
using ReminderService.Application.Auth;
using ReminderService.Application.Errors;

namespace ReminderService.Api.Auth;

internal sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    GetCurrentUser currentUser) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Session";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.GetEndpoint()?.Metadata.GetMetadata<DeliveryWorkerOnlyAttribute>() is not null)
            return AuthenticateResult.NoResult();

        var token = SessionCookie.Read(Context);
        if (token is null)
            return AuthenticateResult.NoResult();

        try
        {
            var user = await currentUser.ExecuteAsync(token, Context.RequestAborted);
            Context.Features.Set(user);
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], SchemeName);
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
        }
        catch (ApplicationErrorException exception) when (exception.Error == ApplicationError.Unauthorized)
        {
            return AuthenticateResult.NoResult();
        }
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        return ApiResponse.WriteErrorAsync(Context, ApiResponse.Unauthorized(Context));
    }
}

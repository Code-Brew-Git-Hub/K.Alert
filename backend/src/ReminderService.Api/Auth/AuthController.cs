using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReminderService.Api.Http;
using ReminderService.Application.Auth;

namespace ReminderService.Api.Auth;

[ApiController]
[Route("api/v1/auth")]
[ServiceFilter(typeof(ValidateCsrfFilter))]
public sealed class AuthController : ControllerBase
{
    [HttpGet("csrf")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Csrf([FromServices] IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return ApiResponse.Success(HttpContext, new { csrfToken = tokens.RequestToken });
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, [FromServices] RegisterUser register,
        CancellationToken cancellationToken)
    {
        var session = await register.ExecuteAsync(request.DisplayName, request.Email, request.Password,
            SessionCookie.Read(HttpContext), cancellationToken);
        SessionCookie.Write(HttpContext, session);
        return ApiResponse.Success(HttpContext, session.User, StatusCodes.Status201Created);
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, [FromServices] SignIn signIn,
        CancellationToken cancellationToken)
    {
        var session = await signIn.ExecuteAsync(request.Email, request.Password, SessionCookie.Read(HttpContext),
            cancellationToken);
        SessionCookie.Write(HttpContext, session);
        return ApiResponse.Success(HttpContext, session.User);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromServices] SignOut signOut, CancellationToken cancellationToken)
    {
        await signOut.ExecuteAsync(SessionCookie.Read(HttpContext), cancellationToken);
        SessionCookie.Delete(HttpContext);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public IActionResult Me()
    {
        return ApiResponse.Success(HttpContext, HttpContext.Features.Get<UserDetails>()!);
    }

    public sealed record RegisterRequest(string? DisplayName, string? Email, string? Password);

    public sealed record LoginRequest(string? Email, string? Password);
}

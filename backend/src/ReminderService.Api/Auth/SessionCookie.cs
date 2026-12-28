using ReminderService.Application.Auth;

namespace ReminderService.Api.Auth;

internal static class SessionCookie
{
    private const string Name = "__Host-kalert-session";

    public static string? Read(HttpContext context)
    {
        return context.Request.Cookies[Name];
    }

    public static void Write(HttpContext context, AuthenticatedUser session)
    {
        var options = CreateOptions();
        options.Expires = session.ExpiresAt;
        context.Response.Cookies.Append(Name, session.SessionToken, options);
    }

    public static void Delete(HttpContext context)
    {
        context.Response.Cookies.Delete(Name, CreateOptions());
    }

    private static CookieOptions CreateOptions()
    {
        return new CookieOptions
        {
            Path = "/",
            Secure = true,
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            IsEssential = true
        };
    }
}

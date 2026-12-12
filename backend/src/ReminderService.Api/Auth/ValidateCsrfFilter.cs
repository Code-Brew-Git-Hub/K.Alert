using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc.Filters;
using ReminderService.Api.Http;

namespace ReminderService.Api.Auth;

internal sealed class ValidateCsrfFilter(IAntiforgery antiforgery) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
            return;

        if (await antiforgery.IsRequestValidAsync(context.HttpContext))
            return;

        context.Result = ApiResponse.Error(context.HttpContext, StatusCodes.Status403Forbidden,
            "csrf_validation_failed", "Не удалось проверить запрос. Обновите страницу и повторите действие");
    }
}

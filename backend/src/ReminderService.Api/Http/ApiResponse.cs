using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using ReminderService.Application.Common;
using ReminderService.Contracts;

namespace ReminderService.Api.Http;

internal static class ApiResponse
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    public static ObjectResult Success<T>(HttpContext context, T data, int statusCode = StatusCodes.Status200OK)
    {
        return new ObjectResult(new ApiEnvelope<T>(data, null, null, NoErrors, context.TraceIdentifier))
        {
            StatusCode = statusCode
        };
    }

    public static JsonResult Error(HttpContext context, int statusCode, string code, string message,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        return new JsonResult(new ApiEnvelope<object>(null, code, message, errors ?? NoErrors, context.TraceIdentifier))
        {
            StatusCode = statusCode
        };
    }

    public static ObjectResult Page<T, TResponse>(HttpContext context, PagedResult<T> result, Func<T, TResponse> map)
    {
        return Success(context,
            new { items = result.Items.Select(map).ToArray(), result.Page, result.PageSize, result.TotalCount });
    }

    public static JsonResult Unauthorized(HttpContext context)
    {
        return Error(context, StatusCodes.Status401Unauthorized, "unauthorized", "Необходимо войти в сервис");
    }

    public static JsonResult Validation(HttpContext context, IReadOnlyDictionary<string, string[]> errors)
    {
        return Error(context, StatusCodes.Status400BadRequest, "validation_error", "Проверьте заполненные поля",
            errors);
    }

    public static IActionResult InvalidModelState(ActionContext context)
    {
        var errors = new Dictionary<string, string[]>();
        foreach (var (key, entry) in context.ModelState)
        {
            if (entry.ValidationState != ModelValidationState.Invalid)
                continue;

            var field = key switch
            {
                "" or "$" or "request" => "body",
                _ when key.StartsWith("$.", StringComparison.Ordinal) => key[2..],
                _ => key
            };
            errors[field] = field == "body"
                ? ["Передайте корректное тело запроса в JSON."]
                : ["Проверьте значение поля."];
        }

        return Validation(context.HttpContext, errors);
    }

    public static Task WriteErrorAsync(HttpContext context, JsonResult error)
    {
        context.Response.StatusCode = error.StatusCode!.Value;
        return context.Response.WriteAsJsonAsync(error.Value, context.RequestAborted);
    }
}

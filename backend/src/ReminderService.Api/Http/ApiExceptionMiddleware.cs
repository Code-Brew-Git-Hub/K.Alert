using Microsoft.AspNetCore.Mvc;
using ReminderService.Application.Errors;

namespace ReminderService.Api.Http;

internal sealed class ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client is no longer waiting for a response.
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            await ApiResponse.WriteErrorAsync(context, MapError(context, exception));
        }
    }

    private JsonResult MapError(HttpContext context, Exception exception)
    {
        if (exception is ApplicationValidationException validation)
            return ApiResponse.Validation(context, validation.Errors);

        if (exception is BadHttpRequestException { StatusCode: 400 or 415 })
            return ApiResponse.Validation(context,
                new Dictionary<string, string[]> { ["body"] = ["Передайте корректное тело запроса в JSON."] });

        if (exception is ApplicationErrorException applicationError)
        {
            switch (applicationError.Error)
            {
                case ApplicationError.EmailAlreadyExists:
                    return ApiResponse.Error(context, StatusCodes.Status409Conflict,
                        "email_already_exists", "Этот email уже зарегистрирован");
                case ApplicationError.InvalidCredentials:
                    return ApiResponse.Error(context, StatusCodes.Status401Unauthorized,
                        "invalid_credentials", "Неверный email или пароль");
                case ApplicationError.Unauthorized:
                    return ApiResponse.Unauthorized(context);
                case ApplicationError.TeamNotFound:
                    return ApiResponse.Error(context, StatusCodes.Status404NotFound,
                        "team_not_found", "Команда не найдена");
            }
        }

        logger.LogError(exception, "Unhandled API error for request {TraceId}.", context.TraceIdentifier);
        return ApiResponse.Error(context, StatusCodes.Status500InternalServerError,
            "internal_error", "Не удалось выполнить запрос. Попробуйте позже");
    }
}

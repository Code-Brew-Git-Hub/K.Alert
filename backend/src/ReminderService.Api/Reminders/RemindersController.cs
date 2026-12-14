using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReminderService.Api.Auth;
using ReminderService.Api.Http;
using ReminderService.Application.Auth;
using ReminderService.Application.Errors;
using ReminderService.Application.Reminders;
using ReminderService.Domain.Enums;

namespace ReminderService.Api.Reminders;

[ApiController]
[Authorize]
[Route("api/v1/teams/{teamId}/reminders")]
[ServiceFilter(typeof(ValidateCsrfFilter))]
public sealed class RemindersController : ControllerBase
{
    private Guid CurrentUserId => HttpContext.Features.Get<UserDetails>()!.Id;

    [HttpPost]
    public async Task<IActionResult> Create(Guid teamId, CreateReminderRequest request,
        [FromServices] CreateReminder create, CancellationToken cancellationToken)
    {
        var schedule = request.ReadSchedule(requireEndDate: false);
        var command = new CreateReminderCommand(teamId, request.Title ?? "", request.Text ?? "",
            schedule.StartDate, schedule.LocalTime, schedule.TimeZoneId, schedule.RepeatUnit,
            schedule.RepeatInterval, schedule.EndDate);
        var reminder = await create.ExecuteAsync(command, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, ReminderResponse.From(reminder), StatusCodes.Status201Created);
    }

    [HttpGet]
    public async Task<IActionResult> List(Guid teamId, [FromServices] ListReminders list,
        CancellationToken cancellationToken, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null, [FromQuery] string? search = null)
    {
        var filter = status switch
        {
            null when !Request.Query.ContainsKey("status") => (ReminderStatus?)null,
            "Active" => ReminderStatus.Active,
            "Paused" => ReminderStatus.Paused,
            "Completed" => ReminderStatus.Completed,
            _ => throw new ApplicationValidationException("status", "Допустимы Active, Paused и Completed.")
        };
        var result = await list.ExecuteAsync(teamId, CurrentUserId,
            new ListRemindersQuery(page, pageSize, filter, search), cancellationToken);
        return ApiResponse.Page(HttpContext, result, ReminderResponse.From);
    }

    [HttpGet("{reminderId}")]
    public async Task<IActionResult> Get(Guid teamId, Guid reminderId, [FromServices] GetReminder get,
        CancellationToken cancellationToken)
    {
        var reminder = await get.ExecuteAsync(teamId, reminderId, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, ReminderResponse.From(reminder));
    }

    [HttpPatch("{reminderId}")]
    public async Task<IActionResult> Update(Guid teamId, Guid reminderId, UpdateReminderRequest request,
        [FromServices] UpdateReminderContent update, CancellationToken cancellationToken)
    {
        var command = new UpdateReminderContentCommand(teamId, reminderId, ParseVersion(request.Version),
            request.TitleField, request.TextField);
        var reminder = await update.ExecuteAsync(command, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, ReminderResponse.From(reminder));
    }

    [HttpPut("{reminderId}/schedule")]
    public async Task<IActionResult> ChangeSchedule(Guid teamId, Guid reminderId, ChangeScheduleRequest request,
        [FromServices] ChangeReminderSchedule change, CancellationToken cancellationToken)
    {
        var version = ParseVersion(request.Version);
        var schedule = request.ReadSchedule(requireEndDate: true);
        var command = new ChangeReminderScheduleCommand(teamId, reminderId, version, schedule.StartDate,
            schedule.LocalTime, schedule.TimeZoneId, schedule.RepeatUnit, schedule.RepeatInterval, schedule.EndDate);
        var reminder = await change.ExecuteAsync(command, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, ReminderResponse.From(reminder));
    }

    [HttpPost("{reminderId}/pause")]
    public async Task<IActionResult> Pause(Guid teamId, Guid reminderId, ReminderVersionRequest request,
        [FromServices] PauseReminder pause, CancellationToken cancellationToken)
    {
        var command = new ReminderStateCommand(teamId, reminderId, ParseVersion(request.Version));
        var reminder = await pause.ExecuteAsync(command, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, ReminderResponse.From(reminder));
    }

    [HttpPost("{reminderId}/resume")]
    public async Task<IActionResult> Resume(Guid teamId, Guid reminderId, ReminderVersionRequest request,
        [FromServices] ResumeReminder resume, CancellationToken cancellationToken)
    {
        var command = new ReminderStateCommand(teamId, reminderId, ParseVersion(request.Version));
        var reminder = await resume.ExecuteAsync(command, CurrentUserId, cancellationToken);
        return ApiResponse.Success(HttpContext, ReminderResponse.From(reminder));
    }

    [HttpDelete("{reminderId}")]
    public async Task<IActionResult> Delete(Guid teamId, Guid reminderId, [FromQuery] string? version,
        [FromServices] DeleteReminder delete, CancellationToken cancellationToken)
    {
        var command = new ReminderStateCommand(teamId, reminderId, ParseVersion(version));
        await delete.ExecuteAsync(command, CurrentUserId, cancellationToken);
        return NoContent();
    }

    private static long ParseVersion(string? value) =>
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var version) && version > 0
            ? version
            : throw new ApplicationValidationException("version", "Укажите положительную версию напоминания.");
}

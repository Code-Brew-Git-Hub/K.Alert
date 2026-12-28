using ReminderService.Application.Errors;
using ReminderService.Domain.Enums;

namespace ReminderService.Application.Reminders;

public sealed record ListRemindersQuery(
    int Page = 1,
    int PageSize = 20,
    ReminderStatus? Status = null,
    string? Search = null)
{
    public long Offset => ((long)Page - 1) * PageSize;

    internal ListRemindersQuery NormalizeAndValidate()
    {
        if (Page < 1)
            throw new ApplicationValidationException("page", "Номер страницы должен быть не меньше 1.");
        if (PageSize is < 1 or > 100)
            throw new ApplicationValidationException("pageSize", "Размер страницы должен быть от 1 до 100.");
        if (Status.HasValue &&
            Status is not (ReminderStatus.Active or ReminderStatus.Paused or ReminderStatus.Completed))
            throw new ApplicationValidationException("status", "Допустимы Active, Paused и Completed.");

        var search = Search?.Trim();
        if (search?.Length > 200)
            throw new ApplicationValidationException("search", "Поиск не должен быть длиннее 200 единиц UTF-16.");
        return this with { Search = string.IsNullOrEmpty(search) ? null : search };
    }
}

using ReminderService.Application.Errors;

namespace ReminderService.Application.History;

public sealed record ListOccurrencesQuery(
    int Page = 1,
    int PageSize = 20,
    Guid? ReminderId = null,
    DateTimeOffset? ScheduledFrom = null,
    DateTimeOffset? ScheduledTo = null)
{
    public long Offset => ((long)Page - 1) * PageSize;

    internal void Validate()
    {
        if (Page < 1)
            throw new ApplicationValidationException("page", "Номер страницы должен быть не меньше 1.");
        if (PageSize is < 1 or > 100)
            throw new ApplicationValidationException("pageSize", "Размер страницы должен быть от 1 до 100.");
        if (ReminderId == Guid.Empty)
            throw new ApplicationValidationException("reminderId", "Укажите непустой идентификатор напоминания.");
        if (ScheduledFrom.HasValue && ScheduledFrom.Value.Offset != TimeSpan.Zero)
            throw new ApplicationValidationException("scheduledFrom", "Начало периода должно быть в UTC.");
        if (ScheduledTo.HasValue && ScheduledTo.Value.Offset != TimeSpan.Zero)
            throw new ApplicationValidationException("scheduledTo", "Конец периода должен быть в UTC.");
        if (ScheduledFrom > ScheduledTo)
            throw new ApplicationValidationException("scheduledTo", "Конец периода не может быть раньше начала.");
    }
}

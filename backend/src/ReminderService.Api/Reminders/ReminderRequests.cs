using System.Globalization;
using System.Text.Json.Serialization;
using ReminderService.Application.Common;
using ReminderService.Application.Errors;
using ReminderService.Domain.Enums;

namespace ReminderService.Api.Reminders;

public abstract class ReminderScheduleRequest
{
    public DateOnly? StartLocalDate { get; init; }
    public string? LocalTime { get; init; }
    public string? TimeZoneId { get; init; }
    public string? RepeatUnit { get; init; }

    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int? RepeatInterval
    {
        get => IntervalField.Value;
        init => IntervalField = new OptionalField<int?>(value);
    }

    public DateOnly? EndLocalDate
    {
        get => EndDateField.Value;
        init => EndDateField = new OptionalField<DateOnly?>(value);
    }

    private OptionalField<int?> IntervalField { get; set; }
    private OptionalField<DateOnly?> EndDateField { get; set; }

    internal ReminderScheduleInput ReadSchedule(bool requireEndDate)
    {
        var date = StartLocalDate ?? throw new ApplicationValidationException("startLocalDate", "Укажите дату начала.");
        if (!TimeOnly.TryParseExact(LocalTime, "HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None,
                out var time))
            throw new ApplicationValidationException("localTime", "Укажите время в формате HH:mm:ss.");
        if (string.IsNullOrWhiteSpace(TimeZoneId))
            throw new ApplicationValidationException("timeZoneId", "Укажите часовой пояс IANA.");

        var unit = RepeatUnit switch
        {
            "None" => Domain.Enums.RepeatUnit.None,
            "Day" => Domain.Enums.RepeatUnit.Day,
            "Week" => Domain.Enums.RepeatUnit.Week,
            "Month" => Domain.Enums.RepeatUnit.Month,
            "Year" => Domain.Enums.RepeatUnit.Year,
            _ => throw new ApplicationValidationException("repeatUnit", "Допустимы None, Day, Week, Month и Year.")
        };
        if (!IntervalField.IsSpecified)
            throw new ApplicationValidationException("repeatInterval", "Передайте интервал повторения или null.");
        if (requireEndDate && !EndDateField.IsSpecified)
            throw new ApplicationValidationException("endLocalDate", "Передайте конечную дату или null.");

        return new ReminderScheduleInput(date, time, TimeZoneId, unit, RepeatInterval, EndLocalDate);
    }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateReminderRequest : ReminderScheduleRequest
{
    public string? Title { get; init; }
    public string? Text { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ChangeScheduleRequest : ReminderScheduleRequest
{
    public string? Version { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateReminderRequest
{
    public string? Version { get; init; }

    public string? Title
    {
        get => TitleField.Value;
        init => TitleField = new OptionalField<string>(value);
    }

    public string? Text
    {
        get => TextField.Value;
        init => TextField = new OptionalField<string>(value);
    }

    internal OptionalField<string> TitleField { get; private set; }
    internal OptionalField<string> TextField { get; private set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReminderVersionRequest(string? Version);

internal sealed record ReminderScheduleInput(
    DateOnly StartDate,
    TimeOnly LocalTime,
    string TimeZoneId,
    RepeatUnit RepeatUnit,
    int? RepeatInterval,
    DateOnly? EndDate);

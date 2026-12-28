using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.Application.Errors;

public sealed class ApplicationValidationException : ApplicationErrorException
{
    public ApplicationValidationException(string field, string message)
        : base(ApplicationError.ValidationError, "Проверьте поля запроса.")
    {
        Errors = new Dictionary<string, string[]>
        {
            [field] = [message]
        }.AsReadOnly();
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public static ApplicationValidationException FromDomain(DomainValidationException exception)
    {
        var field = exception.Error switch
        {
            DomainValidationError.InvalidDisplayName => "displayName",
            DomainValidationError.InvalidEmail => "email",
            DomainValidationError.InvalidName => "name",
            DomainValidationError.InvalidRole => "role",
            DomainValidationError.InvalidTitle => "title",
            DomainValidationError.InvalidText => "text",
            DomainValidationError.InvalidStartLocalDate => "startLocalDate",
            DomainValidationError.InvalidTimeZoneId => "timeZoneId",
            DomainValidationError.InvalidRepeatUnit => "repeatUnit",
            DomainValidationError.InvalidRepeatInterval => "repeatInterval",
            DomainValidationError.InvalidEndLocalDate => "endLocalDate",
            _ => throw new ArgumentOutOfRangeException(nameof(exception), exception.Error, null)
        };

        return new ApplicationValidationException(field, exception.Message);
    }
}

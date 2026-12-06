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
}

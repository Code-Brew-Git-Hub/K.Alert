namespace ReminderService.Application.Errors;

public class ApplicationErrorException : Exception
{
    public ApplicationErrorException(ApplicationError error, string message)
        : base(message)
    {
        Error = error;
    }

    public ApplicationError Error { get; }
}

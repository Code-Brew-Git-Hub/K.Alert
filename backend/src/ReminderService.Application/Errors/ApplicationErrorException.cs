namespace ReminderService.Application.Errors;

public class ApplicationErrorException : Exception
{
    public ApplicationErrorException(ApplicationError error, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Error = error;
    }

    public ApplicationError Error { get; }
}

namespace ReminderService.Application.Teams.Invitations;

public sealed class InvitationLinkOptions
{
    public InvitationLinkOptions(Uri applicationBaseUri)
    {
        ArgumentNullException.ThrowIfNull(applicationBaseUri);
        if (!applicationBaseUri.IsAbsoluteUri
            || applicationBaseUri.Scheme is not ("http" or "https")
            || applicationBaseUri.Query.Length != 0 || applicationBaseUri.Fragment.Length != 0)
            throw new ArgumentException("Укажите абсолютный HTTP(S)-адрес интерфейса без query и fragment.",
                nameof(applicationBaseUri));
        ApplicationBaseUri = new Uri(applicationBaseUri.AbsoluteUri.TrimEnd('/') + "/");
    }

    public Uri ApplicationBaseUri { get; }
}

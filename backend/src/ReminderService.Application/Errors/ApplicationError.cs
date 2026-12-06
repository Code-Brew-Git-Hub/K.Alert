namespace ReminderService.Application.Errors;

public enum ApplicationError
{
    TeamNotFound,
    NoActiveChannels,
    ValidationError,
    DeliveryNotFound,
    OccurrenceNotFound,
    ReminderNotFound,
    VersionConflict,
    Forbidden,
    TeamMemberNotFound,
    LastOwner,
    UseLeaveEndpoint,
    InvitationNotFound,
    AlreadyTeamMember,
    ChannelNotFound,
    ConnectionRequestNotFound,
    ConnectionRequestExpired,
    ChatNotSelected,
    TelegramChatUnavailable,
    TelegramTemporarilyUnavailable,
    EmailAlreadyExists,
    InvalidCredentials,
    Unauthorized
}

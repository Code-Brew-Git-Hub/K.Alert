using ReminderService.Application.Auth;
using ReminderService.Application.Channels;
using ReminderService.Application.Channels.Telegram;
using ReminderService.Application.Deliveries;
using ReminderService.Application.History;
using ReminderService.Application.Maintenance;
using ReminderService.Application.Reminders;
using ReminderService.Application.Scheduling;
using ReminderService.Application.Teams;
using ReminderService.Application.Teams.Invitations;
using ReminderService.Application.Teams.Members;

namespace ReminderService.Api;

internal static class ApplicationRegistration
{
    public static void AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new DeliveryClaimOptions());
        services.AddSingleton(new RetryPolicy());
        services.AddSingleton(_ => CreateInvitationLinkOptions(configuration));
        services.AddSingleton(_ => new TelegramConnectionOptions(configuration["Telegram:BotUsername"]
            ?? throw new InvalidOperationException("Set Telegram:BotUsername.")));

        services.AddScoped<UserSessionService>();
        services.AddScoped<RegisterUser>();
        services.AddScoped<SignIn>();
        services.AddScoped<SignOut>();
        services.AddScoped<GetCurrentUser>();

        services.AddScoped<TeamAccessService>();
        services.AddScoped<CreateTeam>();
        services.AddScoped<GetMyTeams>();
        services.AddScoped<GetTeam>();
        services.AddScoped<ListTeamMembers>();
        services.AddScoped<ChangeMemberRole>();
        services.AddScoped<RemoveTeamMember>();
        services.AddScoped<LeaveTeam>();
        services.AddScoped<CreateInvitation>();
        services.AddScoped<ListInvitations>();
        services.AddScoped<PreviewInvitation>();
        services.AddScoped<AcceptInvitation>();
        services.AddScoped<RevokeInvitation>();

        services.AddScoped<ListChannels>();
        services.AddScoped<GetChannel>();
        services.AddScoped<UpdateChannel>();
        services.AddScoped<DeleteChannel>();
        services.AddScoped<StartChatConnection>();
        services.AddScoped<GetChatConnection>();
        services.AddScoped<SelectTelegramChat>();

        services.AddScoped<CreateReminder>();
        services.AddScoped<ListReminders>();
        services.AddScoped<GetReminder>();
        services.AddScoped<UpdateReminderContent>();
        services.AddScoped<ChangeReminderSchedule>();
        services.AddScoped<PauseReminder>();
        services.AddScoped<ResumeReminder>();
        services.AddScoped<DeleteReminder>();

        services.AddScoped<ProcessDueReminders>();
        services.AddScoped<ClaimDeliveries>();
        services.AddScoped<ReportDeliveryResult>();
        services.AddScoped<ResumeBlockedDelivery>();
        services.AddScoped<CancelBlockedDelivery>();
        services.AddScoped<ListOccurrences>();
        services.AddScoped<GetOccurrenceDetails>();

        services.AddScoped<PurgeSessions>();
        services.AddScoped<PurgeChatConnections>();
        services.AddScoped<PurgeDeliveryHistory>();
    }

    private static InvitationLinkOptions CreateInvitationLinkOptions(IConfiguration configuration)
    {
        var value = configuration["Invitations:ApplicationBaseUri"];
        if (!Uri.TryCreate(value, UriKind.Absolute, out var address) || address.UserInfo.Length != 0)
            throw new InvalidOperationException("Set Invitations:ApplicationBaseUri to the public frontend URL.");

        return new InvitationLinkOptions(address);
    }
}

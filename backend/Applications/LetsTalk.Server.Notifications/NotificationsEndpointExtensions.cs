using LetsTalk.Server.Configuration.Validation;
using LetsTalk.Server.Notifications.GraphQL;
using LetsTalk.Server.Notifications.Hubs;

namespace LetsTalk.Server.Notifications;

public static class NotificationsEndpointExtensions
{
    /// <summary>One address in both modes, so the web app needs one setting (spec 007, FR-015).</summary>
    private const string Path = "/notifications";

    /// <summary>Maps the endpoint of the configured mode, and only that one (spec 007, FR-014).</summary>
    public static WebApplication MapNotificationsEndpoint(this WebApplication app)
    {
        if (ApiModes.IsGraphQL(app.Configuration))
        {
            app.MapGraphQLSubscriptions(Path);
        }
        else
        {
            app.MapHub<NotificationHub>(Path);
        }

        return app;
    }
}

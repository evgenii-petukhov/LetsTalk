using HotChocolate.Subscriptions;
using LetsTalk.Server.API.GraphQL.Types;
using LetsTalk.Server.Notifications.Abstractions;

namespace LetsTalk.Server.Notifications.GraphQL;

/// <summary>The GraphQL subscription, the notification channel of GraphQL mode (spec 007, D7 to D9).</summary>
public static class GraphQLServiceCollectionExtensions
{
    private const int MaxExecutionDepth = 6;

    /// <summary>
    /// Notifications that may wait for one connection before the oldest is lost (spec 007, FR-004).
    /// </summary>
    private const int TopicBufferCapacity = 1024;

    public static IServiceCollection AddGraphQLSubscriptions(this IServiceCollection services, bool isDevelopment)
    {
        services.AddScoped<INotificationService, GraphQLNotificationService>();
        services.AddGraphQLServer()
            .AddQueryType<Query>()
            .AddSubscriptionType<Subscription>()
            .AddType<NotificationEventType>()
            .AddType<MessageType>()
            .AddType<ImageType>()
            .AddType<ImagePreviewType>()
            .AddType<LinkPreviewType>()
            .AddType<IncomingCallType>()
            .AddType<EstablishConnectionType>()
            .AddInMemorySubscriptions(new SubscriptionOptions { TopicBufferCapacity = TopicBufferCapacity })
            .AddSocketSessionInterceptor<AuthenticatedSocketInterceptor>()
            .ModifyRequestOptions(options => options.IncludeExceptionDetails = isDevelopment)
            // A signed-in socket can also send queries, so the limits of the API apply (spec 007, FR-010)
            .DisableIntrospection(!isDevelopment)
            .AddMaxExecutionDepthRule(MaxExecutionDepth, skipIntrospectionFields: isDevelopment);

        return services;
    }

    /// <summary>WebSockets only: no HTTP or server-sent event requests.</summary>
    public static WebApplication MapGraphQLSubscriptions(this WebApplication app, string path)
    {
        app.UseWebSockets();
        app.MapGraphQLWebSocket(path);

        return app;
    }
}

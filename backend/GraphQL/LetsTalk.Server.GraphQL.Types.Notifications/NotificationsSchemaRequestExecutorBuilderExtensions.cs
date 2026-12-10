using HotChocolate.Execution.Configuration;
using LetsTalk.Server.GraphQL.Types.Common;
using Microsoft.Extensions.DependencyInjection;

namespace LetsTalk.Server.GraphQL.Types.Notifications;

public static class NotificationsSchemaRequestExecutorBuilderExtensions
{
    /// <summary>
    /// Everything the schema file shows: the subscription, its union and the types in it. The notifications service and
    /// the schema tool both call it, so the file cannot differ from what is served (spec 007, D16).
    /// </summary>
    public static IRequestExecutorBuilder AddNotificationsSchema(this IRequestExecutorBuilder builder) =>
        builder
            .AddQueryType<Query>()
            .AddSubscriptionType<Subscription>()
            .AddType<NotificationEventType>()
            .AddType<MessageType>()
            .AddType<ImageType>()
            .AddType<ImagePreviewType>()
            .AddType<LinkPreviewType>()
            .AddType<IncomingCallType>()
            .AddType<EstablishConnectionType>();
}

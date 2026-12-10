using HotChocolate.Subscriptions;
using LetsTalk.Server.GraphQL.Types.Notifications;
using LetsTalk.Server.Notifications.Abstractions;

namespace LetsTalk.Server.Notifications.GraphQL;

/// <summary>The notification channel of GraphQL mode: publishes to the topic of the recipient.</summary>
public class GraphQLNotificationService(ITopicEventSender sender) : INotificationService
{
    private readonly ITopicEventSender _sender = sender;

    // All kinds share one topic, so it carries object; the runtime type picks the member of the union
    public Task SendNotificationAsync<T>(string accountId, T notification, string typeName) =>
        _sender.SendAsync<object>(NotificationTopics.Of(accountId), notification!).AsTask();
}

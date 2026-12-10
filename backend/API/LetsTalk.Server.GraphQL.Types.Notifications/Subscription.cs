using HotChocolate;
using HotChocolate.Execution;
using HotChocolate.Subscriptions;
using HotChocolate.Types;

namespace LetsTalk.Server.GraphQL.Types.Notifications;

/// <summary>
/// One field for all notifications, so they arrive in the order they were published (spec 007, FR-004).
/// It takes no argument: the account is the one that the socket signed in with.
/// </summary>
public sealed class Subscription(ITopicEventReceiver receiver)
{
    public ValueTask<ISourceStream<object>> SubscribeToNotificationsAsync(
        [GlobalState(NotificationTopics.AccountId)] string accountId,
        CancellationToken cancellationToken) =>
        receiver.SubscribeAsync<object>(NotificationTopics.Of(accountId), cancellationToken);

    [Subscribe(With = nameof(SubscribeToNotificationsAsync))]
    [GraphQLName("notifications")]
    [GraphQLType<NonNullType<NotificationEventType>>]
    public object OnNotification([EventMessage] object notification) => notification;
}

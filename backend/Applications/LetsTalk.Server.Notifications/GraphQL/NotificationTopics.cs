namespace LetsTalk.Server.Notifications.GraphQL;

internal static class NotificationTopics
{
    /// <summary>The signed-in account of a socket, as an item of its request and as state of its operations.</summary>
    public const string AccountId = "AccountId";

    /// <summary>The topic that carries the notifications of one account.</summary>
    public static string Of(string accountId) => $"account:{accountId}";
}

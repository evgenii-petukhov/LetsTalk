namespace LetsTalk.Server.Notifications.GraphQL;

/// <summary>A schema needs a query type; nothing uses this one.</summary>
public sealed class Query
{
    public string GetVersion() => "1";
}

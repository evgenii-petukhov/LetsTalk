namespace LetsTalk.Server.GraphQL.Types.Notifications;

/// <summary>A schema needs a query type; nothing uses this one.</summary>
public sealed class Query
{
    // A property, not a method: it gets no cost directive and is no "could be static" member (plan D16)
    public string Version { get; } = "1";
}

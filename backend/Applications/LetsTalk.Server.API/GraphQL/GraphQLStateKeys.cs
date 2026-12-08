namespace LetsTalk.Server.API.GraphQL;

internal static class GraphQLStateKeys
{
    /// <summary>The signed-in account, put into the request state by <see cref="AuthenticatedRequestInterceptor"/>.</summary>
    public const string AccountId = "accountId";
}

namespace LetsTalk.Server.API.GraphQL;

/// <summary>The values of <c>errors[].extensions.code</c> that the web app tells apart (spec 007, FR-008).</summary>
public static class GraphQLErrorCodes
{
    public const string Unauthenticated = "UNAUTHENTICATED";
    public const string BadRequest = "BAD_REQUEST";
    public const string NotFound = "NOT_FOUND";
    public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";
    public const string Internal = "INTERNAL";
}

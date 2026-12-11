using Microsoft.Extensions.Configuration;

namespace LetsTalk.Server.Configuration.Validation;

/// <summary>
/// The values of <c>Features:ApiMode</c>, which says what the back end serves: one mode at a time
/// (spec 007, FR-013). The value is read without regard to case.
/// </summary>
public static class ApiModes
{
    public const string Rest = "rest";
    public const string GraphQL = "graphql";
    public const string Key = "Features:ApiMode";

    /// <summary>
    /// True for GraphQL mode. An unknown value reads as REST here and stops the service at start through
    /// <see cref="FeaturesSettingsValidator"/>.
    /// </summary>
    public static bool IsGraphQL(IConfiguration configuration) =>
        string.Equals(configuration[Key], GraphQL, StringComparison.OrdinalIgnoreCase);
}

namespace LetsTalk.Server.Configuration.Models;

public class FeaturesSettings
{
    public string? FileStorage { get; set; }

    /// <summary>What the back end serves, <c>rest</c> or <c>graphql</c> (spec 007, FR-013).</summary>
    public string ApiMode { get; set; } = "rest";
}

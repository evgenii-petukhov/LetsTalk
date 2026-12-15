namespace LetsTalk.Server.Authentication.Abstractions;

/// <summary>
/// The claim that tells what a token was issued for. Only a background token carries it, so the API can accept the
/// preview reports from the app's own background processes and from nobody else (spec 008, FR-004).
/// </summary>
public static class TokenUse
{
    /// <summary>The name of the claim.</summary>
    public const string Claim = "use";

    /// <summary>The value of <see cref="Claim"/> in a background token.</summary>
    public const string Background = "background";
}

using System.Text.Json;
using System.Text.Json.Nodes;

namespace LetsTalk.Server.Logging.Abstractions;

/// <summary>
/// Describes a request for a log line without the secret it carries (spec 006, plan D16).
/// The value of the property <c>Token</c> is replaced; a missing token stays null, so the log shows whether one was sent.
/// </summary>
public static class RequestLog
{
    private const string TokenProperty = "Token";
    private const string Mask = "***";

    /// <summary>The text of the request: the JSON of its properties, with the token masked.</summary>
    public static string Describe<T>(T request)
    {
        var json = JsonSerializer.SerializeToNode(request);

        // Only an object has properties; anything else is written as it is, because it has no token
        if (json is JsonObject properties && properties[TokenProperty] is not null)
        {
            properties[TokenProperty] = Mask;
        }

        return json?.ToJsonString() ?? "null";
    }
}

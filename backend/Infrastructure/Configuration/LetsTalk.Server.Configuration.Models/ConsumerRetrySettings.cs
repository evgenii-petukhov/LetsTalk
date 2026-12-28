namespace LetsTalk.Server.Configuration.Models;

/// <summary>
/// How long a consumer waits before it handles a failed message again (spec 012, FR-001 and FR-002).
/// </summary>
public class ConsumerRetrySettings
{
    private static readonly int[] DefaultIntervalsInSeconds = [1, 5, 15];

    /// <summary>
    /// One wait per retry. Null stands for the default of 1, 5 and 15 seconds, and an empty list turns retries off.
    /// </summary>
    // The default is not the initial value: the binder would add the configured waits to it
    public int[]? IntervalsInSeconds { get; set; }

    /// <summary>The waits to use, in order.</summary>
    public TimeSpan[] GetIntervals()
    {
        return [.. (IntervalsInSeconds ?? DefaultIntervalsInSeconds).Select(x => TimeSpan.FromSeconds(x))];
    }
}

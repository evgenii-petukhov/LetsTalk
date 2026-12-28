using LetsTalk.Server.Configuration.Models;

namespace LetsTalk.Server.Configuration.Validation;

public class ConsumerRetrySettingsValidator : SettingsValidatorBase<ConsumerRetrySettings>
{
    public const string Section = "Resilience:Consumer";

    /// <summary>The messages behind a waiting one wait with it, so all waits together are short (spec 012).</summary>
    public const int MaxTotalSeconds = 60;

    protected override string SectionName => Section;

    protected override IEnumerable<string?> GetErrors(ConsumerRetrySettings settings)
    {
        var intervals = settings.IntervalsInSeconds ?? [];
        var key = Key(nameof(settings.IntervalsInSeconds));

        yield return intervals.All(x => x > 0)
            ? null
            : $"{key} must hold positive numbers only, but is {string.Join(", ", intervals)}.";

        yield return intervals.Sum(x => (long)x) <= MaxTotalSeconds
            ? null
            : $"{key} must add up to at most {MaxTotalSeconds} seconds, but is {string.Join(", ", intervals)}.";
    }
}

using LetsTalk.Server.Configuration.Models;

namespace LetsTalk.Server.Configuration.Validation;

public class FeaturesSettingsValidator : SettingsValidatorBase<FeaturesSettings>
{
    public const string Section = "Features";

    protected override string SectionName => Section;

    protected override IEnumerable<string?> GetErrors(FeaturesSettings settings)
    {
        yield return SettingsRules.OneOf(Key(nameof(settings.ApiMode)), settings.ApiMode, ApiModes.Rest, ApiModes.GraphQL);
    }
}

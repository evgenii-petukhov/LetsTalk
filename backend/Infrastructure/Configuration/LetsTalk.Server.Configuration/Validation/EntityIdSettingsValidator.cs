using LetsTalk.Server.Configuration.Models;

namespace LetsTalk.Server.Configuration.Validation;

/// <summary>
/// A required secret with no default and no entry in any appsettings.json (spec 008, FR-009).
/// A message never shows the value.
/// </summary>
public class EntityIdSettingsValidator : SettingsValidatorBase<EntityIdSettings>
{
    public const string Section = "EntityIds";

    private const int MinimumKeyLength = 32;

    protected override string SectionName => Section;

    protected override IEnumerable<string?> GetErrors(EntityIdSettings settings)
    {
        yield return string.IsNullOrWhiteSpace(settings.Key) || settings.Key.Length < MinimumKeyLength
            ? $"{Key(nameof(settings.Key))} must be a secret of at least {MinimumKeyLength} characters when Features:DatabaseMode is mysql"
            : null;
    }
}

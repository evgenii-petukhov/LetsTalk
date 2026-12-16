using LetsTalk.Server.Configuration.Models;

namespace LetsTalk.Server.Configuration.Validation;

/// <summary>
/// The mail server settings have no defaults and no entry in any appsettings.json. A message never shows a value.
/// </summary>
public class EmailSettingsValidator : SettingsValidatorBase<EmailSettings>
{
    public const string Section = "Email";
    public const int MinPort = 1;
    public const int MaxPort = 65535;
    public const int MinAttempts = 1;
    public const int MaxAttempts = 10;
    public const int MinQueueCapacity = 1;
    public const int MaxQueueCapacity = 100000;

    public static readonly TimeSpan MinRetryDelay = TimeSpan.Zero;
    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromMinutes(5);

    protected override string SectionName => Section;

    protected override IEnumerable<string?> GetErrors(EmailSettings settings)
    {
        yield return SettingsRules.NotEmpty(Key(nameof(settings.SenderEmail)), settings.SenderEmail);
        yield return SettingsRules.NotEmpty(Key(nameof(settings.SenderName)), settings.SenderName);
        yield return SettingsRules.NotEmpty(Key(nameof(settings.Server)), settings.Server);
        yield return SettingsRules.Range(Key(nameof(settings.Port)), settings.Port, MinPort, MaxPort);
        yield return SettingsRules.NotEmpty(Key(nameof(settings.UserName)), settings.UserName);
        yield return SettingsRules.NotEmpty(Key(nameof(settings.Password)), settings.Password);
        yield return SettingsRules.Range(Key(nameof(settings.MaxAttempts)), settings.MaxAttempts, MinAttempts, MaxAttempts);
        yield return SettingsRules.Range(Key(nameof(settings.RetryDelay)), settings.RetryDelay, MinRetryDelay, MaxRetryDelay);
        yield return SettingsRules.Range(Key(nameof(settings.QueueCapacity)), settings.QueueCapacity, MinQueueCapacity, MaxQueueCapacity);
    }
}

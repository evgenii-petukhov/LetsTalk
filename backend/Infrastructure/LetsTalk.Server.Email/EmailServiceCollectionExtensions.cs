using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Configuration.Validation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace LetsTalk.Server.Email;

public static class EmailServiceCollectionExtensions
{
    /// <summary>
    /// Registers the email queue and the background job that sends from it. Call it only in the service that sends
    /// the emails (the API). When the mail settings are wrong, every environment but Development stops at start;
    /// Development starts with emails disabled (spec 010, FR-009, FR-012).
    /// </summary>
    public static IServiceCollection AddEmail(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var section = configuration.GetSection(EmailSettingsValidator.Section);
        var settings = section.Get<EmailSettings>() ?? new EmailSettings();
        var result = new EmailSettingsValidator().Validate(null, settings);

        if (!result.Succeeded && environment.IsDevelopment())
        {
            services.AddSingleton<IEmailQueue, DisabledEmailQueue>();
            services.AddHostedService(provider => new DisabledEmailNotice(
                [.. result.Failures!],
                provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<DisabledEmailNotice>>()));
            return services;
        }

        services.AddValidatedSettings<EmailSettings, EmailSettingsValidator>(configuration, EmailSettingsValidator.Section);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ChannelEmailQueue>();
        services.AddSingleton<IEmailQueue>(provider => provider.GetRequiredService<ChannelEmailQueue>());
        services.AddSingleton<IEmailSender, MailKitEmailSender>();
        services.AddHostedService<EmailBackgroundService>();

        return services;
    }
}

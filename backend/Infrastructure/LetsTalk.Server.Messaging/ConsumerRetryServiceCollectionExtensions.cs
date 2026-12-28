using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Configuration.Validation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LetsTalk.Server.Messaging;

public static class ConsumerRetryServiceCollectionExtensions
{
    /// <summary>Reads the section <c>Resilience:Consumer</c> and checks it when the service starts.</summary>
    public static IServiceCollection AddConsumerRetrySettings(this IServiceCollection services, IConfiguration configuration)
    {
        return services.AddValidatedSettings<ConsumerRetrySettings, ConsumerRetrySettingsValidator>(
            configuration,
            ConsumerRetrySettingsValidator.Section);
    }
}

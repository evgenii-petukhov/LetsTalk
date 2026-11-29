using LetsTalk.Server.Configuration.Validation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using LetsTalk.Server.Configuration.Models;

namespace LetsTalk.Server.Resilience.Http;

public static class HttpRetryServiceCollectionExtensions
{
    /// <summary>
    /// Binds the <c>Resilience:Http</c> section to <see cref="HttpRetrySettings"/> and checks it when the service
    /// starts (spec 005 and 006). Every client that uses <see cref="AddHttpRetry"/> reads these numbers.
    /// </summary>
    public static IServiceCollection AddHttpRetrySettings(this IServiceCollection services, IConfiguration configuration)
    {
        return services.AddValidatedSettings<HttpRetrySettings, HttpRetrySettingsValidator>(
            configuration, HttpRetrySettingsValidator.Section);
    }

    /// <summary>
    /// Repeats the failed calls of this client by the rules of <see cref="HttpRetryPipeline"/>. <paramref name="target"/>
    /// names the client in the warning that each repeat writes. Needs <see cref="AddHttpRetrySettings"/>.
    /// The client's own timeout (100 s for the whole call, repeats included) is switched off, so that it cannot end a call
    /// before <c>TotalTimeout</c> does (spec 006, FR-003, plan D14).
    /// </summary>
    public static IHttpClientBuilder AddHttpRetry(this IHttpClientBuilder builder, string target)
    {
        builder.ConfigureHttpClient(client => client.Timeout = Timeout.InfiniteTimeSpan);
        builder.AddResilienceHandler("retry", (pipeline, context) =>
        {
            var settings = context.ServiceProvider.GetRequiredService<IOptions<HttpRetrySettings>>().Value;
            var logger = context.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(HttpRetryPipeline).FullName!);
            HttpRetryPipeline.Configure(pipeline, settings, retry =>
                HttpRetryLog.Retrying(logger, target, retry.Attempt, retry.Reason, retry.Delay.TotalSeconds));
        });

        return builder;
    }
}

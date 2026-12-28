using Confluent.Kafka;
using LetsTalk.Server.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LetsTalk.Server.Messaging;

public static class DeadLetterServiceCollectionExtensions
{
    /// <summary>Registers the client that writes the dead letter topics of the Kafka broker mode.</summary>
    public static IServiceCollection AddDeadLetterProducer(this IServiceCollection services, IConfiguration configuration)
    {
        return services.AddSingleton(_ => new ProducerBuilder<byte[], byte[]>(new ProducerConfig
        {
            BootstrapServers = ConfigurationHelper.GetKafkaSettings(configuration).Url,
            Acks = Acks.All,
            AllowAutoCreateTopics = true,
            // A failed attempt is reported and logged, instead of being repeated inside the client for minutes
            MessageTimeoutMs = 30_000
        }).Build());
    }
}

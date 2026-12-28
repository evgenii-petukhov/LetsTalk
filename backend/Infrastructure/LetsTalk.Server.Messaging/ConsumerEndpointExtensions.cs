using Confluent.Kafka;
using LetsTalk.Server.Configuration.Models;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.Messaging;

/// <summary>The rules of the broker endpoints, the same for every consuming service (spec 012).</summary>
public static class ConsumerEndpointExtensions
{
    private const string DeadLetterTopicSuffix = "-dlt";

    /// <summary>
    /// Handles a failed message again after the configured waits, and logs each attempt that fails.
    /// Call it before the consumer is configured, or it does not apply to it.
    /// </summary>
    public static void UseConsumerRetry(this IReceiveEndpointConfigurator endpoint, IServiceProvider provider)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        var intervals = provider.GetRequiredService<IOptions<ConsumerRetrySettings>>().Value.GetIntervals();
        var observer = new ConsumerRetryLog(provider.GetRequiredService<ILogger<ConsumerRetryLog>>());

        endpoint.UseMessageRetry(retry =>
        {
            // MassTransit refuses an empty list
            if (intervals.Length == 0)
            {
                retry.None();
            }
            else
            {
                retry.Intervals(intervals);
            }

            retry.ConnectRetryObserver(observer);
        });
    }

    /// <summary>
    /// Reports each message to the broker as soon as it is done, not in batches, so that a service that is killed
    /// gets as few messages again as possible (spec 012, FR-009).
    /// </summary>
    public static void UseCommitPerMessage(this IKafkaTopicReceiveEndpointConfigurator endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        endpoint.CheckpointMessageCount = 1;
    }

    /// <summary>
    /// Stores a message that fails on every attempt, or cannot be read, in the topic named after
    /// <paramref name="topic"/> with the ending <c>-dlt</c> (spec 012, FR-004). The keys are read as bytes, so that
    /// the dead letter keeps them.
    /// </summary>
    public static void UseDeadLetterTopic<TValue>(
        this IKafkaTopicReceiveEndpointConfigurator<byte[], TValue> endpoint,
        IServiceProvider provider,
        string? topic)
        where TValue : class
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        var filter = new DeadLetterFilter(
            provider.GetRequiredService<IProducer<byte[], byte[]>>(),
            topic + DeadLetterTopicSuffix,
            provider.GetRequiredService<ILogger<DeadLetterFilter>>());

        endpoint.SetKeyDeserializer(Deserializers.ByteArray);
        endpoint.ConfigureError(error => error.UseFilter(filter));
    }
}

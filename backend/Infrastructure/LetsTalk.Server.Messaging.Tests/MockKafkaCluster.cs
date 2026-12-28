using Confluent.Kafka;

namespace LetsTalk.Server.Messaging.Tests;

/// <summary>One Kafka broker in memory, provided by the Kafka client library itself. It needs no installation.</summary>
public sealed class MockKafkaCluster : IDisposable
{
    /// <summary>The number of partitions of a topic that the mock broker makes on first use.</summary>
    public const int Partitions = 4;

    private readonly IProducer<byte[], byte[]> _owner;

    public MockKafkaCluster()
    {
        var config = new ProducerConfig();
        config.Set("test.mock.num.brokers", "1");
        _owner = new ProducerBuilder<byte[], byte[]>(config).Build();

        using var admin = new DependentAdminClientBuilder(_owner.Handle).Build();
        BootstrapServers = string.Join(
            ",",
            admin.GetMetadata(TimeSpan.FromSeconds(10)).Brokers.Select(x => $"{x.Host}:{x.Port}"));
    }

    public string BootstrapServers { get; }

    // The cluster lives as long as the client that made it
    public void Dispose() => _owner.Dispose();
}

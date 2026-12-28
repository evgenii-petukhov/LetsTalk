using System.Collections.Concurrent;
using System.Text;
using Confluent.Kafka;
using FluentAssertions;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace LetsTalk.Server.Messaging.Tests;

/// <summary>
/// The endpoint rules on the real Kafka pipeline of MassTransit, against the mock broker that is built into the
/// Kafka client library (spec 012, FR-004 to FR-006 and FR-009).
/// </summary>
[TestFixture]
public class KafkaPipelineTests
{
    private const string MessageKey = "test-key";
    private const string Good = """{"text":"good"}""";
    private const string Bad = """{"text":"bad"}""";
    private const string NotJson = "this is not JSON";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private MockKafkaCluster _cluster = null!;
    private string _topic = null!;
    private string _group = null!;
    private Handled _handled = null!;

    [OneTimeSetUp]
    public void StartCluster() => _cluster = new MockKafkaCluster();

    [OneTimeTearDown]
    public void StopCluster() => _cluster.Dispose();

    [SetUp]
    public void SetUp()
    {
        _topic = "topic-" + Guid.NewGuid().ToString("N");
        // A group of its own: joining one that another test just used waits until its old member has expired
        _group = "group-" + _topic;
        _handled = new Handled();
    }

    [Test]
    public async Task Endpoint_WhenEveryAttemptFails_ShouldStoreADeadLetterAndGoOn()
    {
        // Arrange
        await ProduceAsync(Bad);
        await ProduceAsync(Good);
        await using var provider = Build();
        var bus = provider.GetRequiredService<IBusControl>();

        // Act
        await bus.StartAsync();
        var letter = Read(_topic + "-dlt");
        await WaitForAsync(() => _handled.Texts.Contains("good"));
        await WaitForAsync(() => CommittedOffset() == 2);
        await bus.StopAsync();

        // Assert
        Encoding.UTF8.GetString(letter.Message.Key).Should().Be(MessageKey);
        Encoding.UTF8.GetString(letter.Message.Value).Should().Be(Bad);
        Header(letter, "own-header").Should().Be("own-value");
        Header(letter, "dlt-original-topic").Should().Be(_topic);
        Header(letter, "dlt-original-offset").Should().Be("0");
        Header(letter, "dlt-error-type").Should().Be(typeof(InvalidOperationException).FullName);
        _handled.Texts.Should().Equal("bad", "bad", "good");
    }

    [Test]
    public async Task Endpoint_WhenTheMessageCannotBeRead_ShouldStoreADeadLetterAtOnce()
    {
        // Arrange
        await ProduceAsync(NotJson);
        await using var provider = Build();
        var bus = provider.GetRequiredService<IBusControl>();

        // Act
        await bus.StartAsync();
        var letter = Read(_topic + "-dlt");
        await WaitForAsync(() => CommittedOffset() == 1);
        await bus.StopAsync();

        // Assert
        Encoding.UTF8.GetString(letter.Message.Value).Should().Be(NotJson);
        _handled.Texts.Should().BeEmpty();
    }

    [Test]
    public async Task Endpoint_WhenTheServiceStopsBeforeTheDeadLetterIsStored_ShouldNotCommitTheMessage()
    {
        // Arrange: the dead letter topic cannot be written to
        await ProduceAsync(Bad);
        var attempts = 0;
        var producer = new Mock<IProducer<byte[], byte[]>>();
        producer
            .Setup(x => x.ProduceAsync(It.IsAny<string>(), It.IsAny<Message<byte[], byte[]>>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                Interlocked.Increment(ref attempts);
                return Task.FromException<DeliveryResult<byte[], byte[]>>(new KafkaException(ErrorCode.Local_MsgTimedOut));
            });
        await using var provider = Build(producer.Object);
        var bus = provider.GetRequiredService<IBusControl>();
        await bus.StartAsync();
        await WaitForAsync(() => Volatile.Read(ref attempts) > 0);

        // Act
        using var stopTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try
        {
            await bus.StopAsync(stopTimeout.Token);
        }
        catch (OperationCanceledException)
        {
            // A host that runs out of time stops the same way
        }

        // Assert
        CommittedOffset().Should().BeLessThanOrEqualTo(0);
    }

    private ServiceProvider Build(IProducer<byte[], byte[]>? deadLetterProducer = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Kafka:Url"] = _cluster.BootstrapServers,
                ["Resilience:Consumer:IntervalsInSeconds:0"] = "1"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_handled);
        services.AddConsumerRetrySettings(configuration);
        services.AddDeadLetterProducer(configuration);
        if (deadLetterProducer is not null)
        {
            services.AddSingleton(deadLetterProducer);
        }

        services.AddMassTransit(x =>
        {
            x.UsingInMemory();
            x.AddRider(rider =>
            {
                rider.AddConsumer<TestConsumer>();
                rider.UsingKafka((context, kafka) =>
                {
                    kafka.Host(_cluster.BootstrapServers);
                    kafka.TopicEndpoint<byte[], TestMessage>(_topic, _group, endpoint =>
                    {
                        endpoint.AutoOffsetReset = AutoOffsetReset.Earliest;
                        endpoint.UseCommitPerMessage();
                        endpoint.UseDeadLetterTopic(context, _topic);
                        endpoint.UseConsumerRetry(context);
                        endpoint.ConfigureConsumer<TestConsumer>(context);
                    });
                });
            });
        });

        return services.BuildServiceProvider(validateScopes: true);
    }

    private async Task ProduceAsync(string value)
    {
        using var producer = new ProducerBuilder<byte[], byte[]>(
            new ProducerConfig { BootstrapServers = _cluster.BootstrapServers, AllowAutoCreateTopics = true }).Build();
        await producer.ProduceAsync(_topic, new Message<byte[], byte[]>
        {
            Key = Encoding.UTF8.GetBytes(MessageKey),
            Value = Encoding.UTF8.GetBytes(value),
            Headers = [new Header("own-header", Encoding.UTF8.GetBytes("own-value"))]
        });
    }

    private ConsumeResult<byte[], byte[]> Read(string topic)
    {
        using var consumer = new ConsumerBuilder<byte[], byte[]>(new ConsumerConfig
        {
            BootstrapServers = _cluster.BootstrapServers,
            GroupId = "reader-" + Guid.NewGuid().ToString("N"),
            AutoOffsetReset = AutoOffsetReset.Earliest,
            AllowAutoCreateTopics = true
        }).Build();
        consumer.Subscribe(topic);

        var until = DateTime.UtcNow + Timeout;
        while (DateTime.UtcNow < until)
        {
            try
            {
                var result = consumer.Consume(TimeSpan.FromMilliseconds(500));
                if (result is not null)
                {
                    return result;
                }
            }
            catch (ConsumeException e) when (e.Error.Code == ErrorCode.UnknownTopicOrPart)
            {
                // Not written yet
            }
        }

        throw new TimeoutException("No message in " + topic);
    }

    // The messages share a key, so they are in one partition, and only that one has a committed offset
    private long CommittedOffset()
    {
        using var consumer = new ConsumerBuilder<byte[], byte[]>(
            new ConsumerConfig { BootstrapServers = _cluster.BootstrapServers, GroupId = _group }).Build();
        var partitions = Enumerable.Range(0, MockKafkaCluster.Partitions).Select(x => new TopicPartition(_topic, x));
        return consumer.Committed(partitions, Timeout).Max(x => x.Offset.Value);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var until = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > until)
            {
                throw new TimeoutException("The expected state was not reached");
            }

            await Task.Delay(200);
        }
    }

    private static string Header(ConsumeResult<byte[], byte[]> result, string name)
    {
        return Encoding.UTF8.GetString(result.Message.Headers.GetLastBytes(name));
    }

    public record TestMessage(string Text);

    public sealed class Handled
    {
        public ConcurrentQueue<string> Texts { get; } = new();
    }

    public sealed class TestConsumer(Handled handled) : IConsumer<TestMessage>
    {
        public Task Consume(ConsumeContext<TestMessage> context)
        {
            handled.Texts.Enqueue(context.Message.Text);
            return context.Message.Text == "bad"
                ? throw new InvalidOperationException("The text is bad")
                : Task.CompletedTask;
        }
    }
}

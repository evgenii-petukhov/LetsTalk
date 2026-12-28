using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LetsTalk.Server.Messaging.Tests;

/// <summary>A consumer on an in-memory endpoint that uses the retry rules of the services (spec 012).</summary>
[TestFixture]
public class ConsumerRetryTests
{
    private const string QueueName = "test-queue";
    private const string IntervalsKey = "Resilience:Consumer:IntervalsInSeconds";
    private const string SecretText = "secret text of the message";

    [Test]
    public async Task UseConsumerRetry_WhenTheFailurePasses_ShouldFinishTheWork()
    {
        // Arrange
        var attempts = new Attempts(failures: 1);

        // Act
        var logs = await ConsumeAsync(attempts, (IntervalsKey + ":0", "1"));

        // Assert
        attempts.Count.Should().Be(2);
        logs.Should().ContainSingle(x => x.Level == LogLevel.Warning)
            .Which.Text.Should().Contain(nameof(InvalidOperationException)).And.Contain(QueueName);
    }

    [Test]
    public async Task UseConsumerRetry_WhenEveryAttemptFails_ShouldStopAfterTheConfiguredRetries()
    {
        // Arrange
        var attempts = new Attempts(failures: int.MaxValue);

        // Act
        var logs = await ConsumeAsync(attempts, (IntervalsKey + ":0", "1"));

        // Assert
        attempts.Count.Should().Be(2);
        logs.Should().ContainSingle(x => x.Level == LogLevel.Error)
            .Which.Text.Should().Contain(nameof(InvalidOperationException)).And.Contain(QueueName);
        logs.Should().NotContain(x => x.Text.Contains(SecretText));
    }

    [Test]
    public async Task UseConsumerRetry_WhenTheListIsEmpty_ShouldNotRetryButLogTheFailure()
    {
        // Arrange
        var attempts = new Attempts(failures: int.MaxValue);

        // Act
        var logs = await ConsumeAsync(attempts, (IntervalsKey, string.Empty));

        // Assert
        attempts.Count.Should().Be(1);
        logs.Should().ContainSingle(x => x.Level == LogLevel.Error);
        logs.Should().NotContain(x => x.Level == LogLevel.Warning);
    }

    private static async Task<IReadOnlyCollection<LogEntry>> ConsumeAsync(Attempts attempts, params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(x => x.Key, x => (string?)x.Value))
            .Build();
        var logs = new ListLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(x => x.AddProvider(logs));
        services.AddSingleton(attempts);
        services.AddConsumerRetrySettings(configuration);
        services.AddMassTransitTestHarness(x =>
        {
            x.AddConsumer<FailingConsumer>();
            x.UsingInMemory((context, bus) => bus.ReceiveEndpoint(QueueName, endpoint =>
            {
                endpoint.UseConsumerRetry(context);
                endpoint.ConfigureConsumer<FailingConsumer>(context);
            }));
        });

        await using var provider = services.BuildServiceProvider(validateScopes: true);
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        var endpoint = await harness.Bus.GetSendEndpoint(new Uri("queue:" + QueueName));
        await endpoint.Send(new TestMessage(SecretText));
        await harness.Consumed.Any<TestMessage>();
        await harness.Stop();

        // MassTransit writes its own log lines; only the ones of the retry rules are checked
        return [.. logs.Entries.Where(x => x.Category.StartsWith("LetsTalk.", StringComparison.Ordinal))];
    }

    public record TestMessage(string Text);

    public sealed class Attempts(int failures)
    {
        public int Count { get; private set; }

        public void Run(string text)
        {
            Count++;
            if (Count <= failures)
            {
                throw new InvalidOperationException(text);
            }
        }
    }

    public sealed class FailingConsumer(Attempts attempts) : IConsumer<TestMessage>
    {
        public Task Consume(ConsumeContext<TestMessage> context)
        {
            attempts.Run(context.Message.Text);
            return Task.CompletedTask;
        }
    }
}

using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.ImageProcessing.Service.Tests;

/// <summary>The consumer of the service retries a failed message (spec 012, FR-001 to FR-003).</summary>
[TestFixture]
public class ConsumerRetryRegistrationTests
{
    private const string KafkaMode = "kafka";
    private const string AwsMode = "aws";
    private const string IntervalKey = "Resilience:Consumer:IntervalsInSeconds:0";

    [Test]
    public async Task AddImageProcessingServiceServices_ShouldReadTheWaitingTimes()
    {
        // Arrange
        await using var provider = Build(KafkaMode, (IntervalKey, "2"));

        // Act
        var settings = provider.GetRequiredService<IOptions<ConsumerRetrySettings>>().Value;

        // Assert
        settings.GetIntervals().Should().Equal(TimeSpan.FromSeconds(2));
    }

    [TestCase(KafkaMode)]
    [TestCase(AwsMode)]
    public async Task AddImageProcessingServiceServices_ShouldConfigureTheBus(string brokerMode)
    {
        // Arrange
        await using var provider = Build(brokerMode);

        // Act
        var bus = provider.GetRequiredService<IBusControl>();

        // Assert
        bus.Should().NotBeNull();
    }

    [TestCase(KafkaMode)]
    [TestCase(AwsMode)]
    public async Task AddImageProcessingServiceServices_WhenAWaitingTimeIsWrong_ShouldFailValidationNamingTheKey(string brokerMode)
    {
        // Arrange
        await using var provider = Build(brokerMode, (IntervalKey, "0"));

        // Act
        var act = () => provider.GetRequiredService<IOptions<ConsumerRetrySettings>>().Value;

        // Assert
        act.Should().Throw<OptionsValidationException>().WithMessage("*Resilience:Consumer:IntervalsInSeconds*");
    }

    private static ServiceProvider Build(string brokerMode, params (string Key, string Value)[] extra)
    {
        var values = new Dictionary<string, string?>
        {
            ["Features:EventBrokerMode"] = brokerMode,
            ["Kafka:Url"] = "127.0.0.1:9092",
            ["Kafka:GroupId"] = "test",
            ["Topics:ImageResizeRequest"] = "test-topic",
            ["Queues:ImageResizeRequest"] = "test-queue",
            ["Aws:Region"] = "eu-central-1",
            ["Aws:AccessKey"] = "test-access-key",
            ["Aws:SecretKey"] = "test-secret-key"
        };
        foreach (var (key, value) in extra)
        {
            values[key] = value;
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddImageProcessingServiceServices(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        return services.BuildServiceProvider();
    }
}

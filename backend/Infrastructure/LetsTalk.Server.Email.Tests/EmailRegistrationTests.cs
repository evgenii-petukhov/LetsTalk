using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace LetsTalk.Server.Email.Tests;

[TestFixture]
public class EmailRegistrationTests
{
    private const string Secret = "not-a-real-secret";
    private const string Address = "reader@example.com";

    [Test]
    public void AddEmail_WhenSettingsAreValid_ShouldRegisterTheQueueTheSenderAndTheHostedService()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();

        // Act
        services.AddEmail(Configuration(valid: true), Environment(Environments.Production));
        using var provider = services.BuildServiceProvider();

        // Assert
        provider.GetRequiredService<IEmailQueue>().Should().BeOfType<ChannelEmailQueue>();
        provider.GetRequiredService<IEmailSender>().Should().BeOfType<MailKitEmailSender>();
        provider.GetServices<IHostedService>().Should().ContainSingle(service => service is EmailBackgroundService);
        provider.GetRequiredService<IOptions<EmailSettings>>().Value.Server.Should().Be("smtp.example.com");
    }

    [Test]
    public void AddEmail_WhenSettingsAreValid_ShouldShareOneQueueBetweenTheHandlerAndTheJob()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddEmail(Configuration(valid: true), Environment(Environments.Production));
        using var provider = services.BuildServiceProvider();

        // Act and assert
        provider.GetRequiredService<IEmailQueue>().Should().BeSameAs(provider.GetRequiredService<ChannelEmailQueue>());
    }

    [TestCase("Production")]
    [TestCase("Staging")]
    public void AddEmail_WhenASettingIsMissingOutsideDevelopment_ShouldFailValidationWithoutShowingValues(string environment)
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddEmail(Configuration(valid: false), Environment(environment));
        using var provider = services.BuildServiceProvider();

        // Act
        var act = () => provider.GetRequiredService<IOptions<EmailSettings>>().Value;

        // Assert
        var message = act.Should().Throw<OptionsValidationException>().Which.Message;
        message.Should().Contain("Email:Password must be set.").And.NotContain(Secret);
    }

    [Test]
    public void AddEmail_WhenASettingIsMissingInDevelopment_ShouldRegisterTheDisabledQueueAndNoJob()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();

        // Act
        services.AddEmail(Configuration(valid: false), Environment(Environments.Development));
        using var provider = services.BuildServiceProvider();

        // Assert
        provider.GetRequiredService<IEmailQueue>().Should().BeOfType<DisabledEmailQueue>();
        provider.GetService<IEmailSender>().Should().BeNull();
        provider.GetServices<IHostedService>().Should().NotContain(service => service is EmailBackgroundService);
    }

    [Test]
    public async Task AddEmail_WhenDisabled_ShouldWarnOnceWithKeyNamesOnly()
    {
        // Arrange
        var logger = new ListLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(logger));
        services.AddEmail(Configuration(valid: false), Environment(Environments.Development));
        using var provider = services.BuildServiceProvider();

        // Act
        foreach (var hosted in provider.GetServices<IHostedService>())
        {
            await hosted.StartAsync(CancellationToken.None);
        }

        // Assert
        var warnings = logger.Entries.Where(entry => entry.Level == LogLevel.Warning).ToList();
        warnings.Should().ContainSingle();
        warnings[0].Message.Should().Contain("Email:Password").And.Contain("disabled").And.NotContain("smtp.example.com");
    }

    [Test]
    public async Task EnqueueAsync_WhenEmailsAreDisabled_ShouldSucceedAndSendNothing()
    {
        // Arrange
        var queue = new DisabledEmailQueue(Microsoft.Extensions.Logging.Abstractions.NullLogger<DisabledEmailQueue>.Instance);

        // Act
        var act = () => queue.EnqueueAsync(new EmailMessage(Address, "subject", "plain", "html"), CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
    }

    private static IConfiguration Configuration(bool valid)
    {
        var values = new Dictionary<string, string?>
        {
            ["Email:SenderEmail"] = "noreply@example.com",
            ["Email:SenderName"] = "LetsTalk",
            ["Email:Server"] = "smtp.example.com",
            ["Email:Port"] = "587",
            ["Email:UserName"] = "user"
        };
        if (valid)
        {
            values["Email:Password"] = Secret;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static IHostEnvironment Environment(string name)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(x => x.EnvironmentName).Returns(name);
        return environment.Object;
    }

    private sealed class ListLoggerProvider : ILoggerProvider
    {
        private readonly object _lock = new();
        private readonly List<(LogLevel Level, string Message)> _entries = [];

        public IReadOnlyList<(LogLevel Level, string Message)> Entries
        {
            get { lock (_lock) { return [.. _entries]; } }
        }

        public ILogger CreateLogger(string categoryName) => new ListLogger(this);

        public void Dispose()
        {
        }

        private sealed class ListLogger(ListLoggerProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (owner._lock)
                {
                    owner._entries.Add((logLevel, formatter(state, exception)));
                }
            }
        }
    }
}

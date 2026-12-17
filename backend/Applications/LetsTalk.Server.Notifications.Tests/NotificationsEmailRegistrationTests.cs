using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Email;
using LetsTalk.Server.Notifications.Abstractions;
using LetsTalk.Server.Notifications.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.Notifications.Tests;

/// <summary>The Notifications service sends the email about a missed message itself (spec 011, FR-007).</summary>
[TestFixture]
public class NotificationsEmailRegistrationTests
{
    [Test]
    public async Task AddNotificationsServices_WhenTheMailSettingsAreSet_ShouldRegisterTheEmailJobAndTheEmailer()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddNotificationsServices(Configuration(withMailSettings: true), isDevelopment: false);

        // Act
        await using var provider = services.BuildServiceProvider();

        // Assert
        provider.GetRequiredService<IEmailQueue>().Should().BeOfType<ChannelEmailQueue>();
        provider.GetRequiredService<IOfflineMessageEmailer>().Should().BeOfType<OfflineMessageEmailer>();
        provider.GetServices<IHostedService>().Should().ContainSingle(x => x is EmailBackgroundService);
    }

    [Test]
    public async Task AddNotificationsServices_WhenInDevelopmentWithoutMailSettings_ShouldStartWithEmailsDisabled()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddNotificationsServices(Configuration(withMailSettings: false), isDevelopment: true);

        // Act
        await using var provider = services.BuildServiceProvider();

        // Assert
        provider.GetRequiredService<IEmailQueue>().Should().BeOfType<DisabledEmailQueue>();
        provider.GetServices<IHostedService>().Should().NotContain(x => x is EmailBackgroundService);
        provider.GetRequiredService<IOfflineMessageEmailer>().Should().NotBeNull();
    }

    [Test]
    public void AddNotificationsServices_WhenNotInDevelopmentAndTheMailSettingsAreMissing_ShouldFailValidationNamingTheKey()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddNotificationsServices(Configuration(withMailSettings: false), isDevelopment: false);
        using var provider = services.BuildServiceProvider();

        // Act
        var act = () => provider.GetRequiredService<IOptions<EmailSettings>>().Value;

        // Assert
        act.Should().Throw<OptionsValidationException>().WithMessage("*Email:Server must be set.*");
    }

    [Test]
    public void AddNotificationsServices_ShouldReadTheAddressOfTheWebApp()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddNotificationsServices(Configuration(withMailSettings: true), isDevelopment: false);
        using var provider = services.BuildServiceProvider();

        // Act
        var settings = provider.GetRequiredService<IOptions<ApplicationUrlSettings>>().Value;

        // Assert
        settings.Frontend.Should().Be("https://app.example.com");
    }

    [Test]
    public void AddNotificationsServices_ShouldRegisterTheConnectionManagerAsOneInstanceForTheEmailerAndTheHub()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddNotificationsServices(Configuration(withMailSettings: true), isDevelopment: false);
        using var provider = services.BuildServiceProvider();

        // Act and assert
        provider.GetRequiredService<IConnectionManager>().Should().BeSameAs(provider.GetRequiredService<IConnectionManager>());
    }

    private static IConfiguration Configuration(bool withMailSettings)
    {
        var values = new Dictionary<string, string?>
        {
            ["Kafka:Url"] = "127.0.0.1:9092",
            ["Kafka:GroupId"] = "test",
            ["Topics:Notification"] = "test-notification-topic",
            ["ApplicationUrls:Frontend"] = "https://app.example.com"
        };
        if (withMailSettings)
        {
            values["Email:SenderEmail"] = "noreply@example.com";
            values["Email:SenderName"] = "LetsTalk";
            values["Email:Server"] = "smtp.example.com";
            values["Email:Port"] = "587";
            values["Email:UserName"] = "test-user";
            values["Email:Password"] = "test-password";
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
}

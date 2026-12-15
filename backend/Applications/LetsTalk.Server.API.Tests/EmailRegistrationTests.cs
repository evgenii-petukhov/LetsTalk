using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.API.Tests;

[TestFixture]
public class EmailRegistrationTests
{
    private const string MySqlConnectionString = "server=localhost; database=letstalk; user=root; password=test";

    [Test]
    public async Task AddApiServices_ShouldRegisterTheEmailJobAndTheQueue()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        await services.AddApiServices(CreateConfiguration(withMailSettings: true));

        // Assert: the API is the only service that sends the emails (spec FR-001)
        services.Should().Contain(descriptor =>
            descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType == typeof(EmailBackgroundService));
        services.Should().Contain(descriptor => descriptor.ServiceType == typeof(IEmailQueue));
    }

    [Test]
    public async Task AddApiServices_WhenInDevelopmentWithoutMailSettings_ShouldStartWithEmailsDisabled()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        await services.AddApiServices(CreateConfiguration(withMailSettings: false), isDevelopment: true);

        // Assert (spec FR-012)
        services.Should().Contain(descriptor =>
            descriptor.ServiceType == typeof(IEmailQueue) && descriptor.ImplementationType == typeof(DisabledEmailQueue));
        services.Should().NotContain(descriptor => descriptor.ImplementationType == typeof(EmailBackgroundService));
    }

    [Test]
    public async Task AddApiServices_WhenNotInDevelopmentAndMailSettingsAreMissing_ShouldFailValidationAtStart()
    {
        // Arrange
        var services = new ServiceCollection();
        await services.AddApiServices(CreateConfiguration(withMailSettings: false));
        using var provider = services.BuildServiceProvider();

        // Act
        var act = () => provider.GetRequiredService<IOptions<EmailSettings>>().Value;

        // Assert (spec AS4.2)
        act.Should().Throw<OptionsValidationException>().WithMessage("*Email:Server must be set.*");
    }

    private static IConfiguration CreateConfiguration(bool withMailSettings)
    {
        var values = new Dictionary<string, string?>
        {
            ["Features:DatabaseMode"] = "mysql",
            ["ConnectionStrings:MySql"] = MySqlConnectionString,
            ["EntityIds:Key"] = "registration-test-secret-of-32-characters",
            ["Kafka:Url"] = "127.0.0.1:9092",
            ["Topics:Notification"] = "test-notification-topic",
            ["Topics:LinkPreviewRequest"] = "test-link-preview-request-topic",
            ["Topics:ImageResizeRequest"] = "test-image-resize-request-topic",
            ["Topics:RemoveImageRequest"] = "test-remove-image-request-topic",
            ["Topics:SendEmailRequest"] = "test-send-email-request-topic"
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

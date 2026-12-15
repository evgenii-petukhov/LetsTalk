using FluentAssertions;
using HotChocolate.Execution;
using LetsTalk.Server.Configuration.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.API.Tests;

[TestFixture]
public class ApiModeRegistrationTests
{
    private const string ApiModeKey = "Features:ApiMode";

    [TestCase(null, false)]
    [TestCase("rest", false)]
    [TestCase("graphql", true)]
    public async Task AddApiServices_ShouldRegisterGraphQLOnlyInGraphQLMode(string? mode, bool expected)
    {
        var services = await AddApiServicesAsync(mode);

        services.Any(x => x.ServiceType == typeof(IRequestExecutorProvider)).Should().Be(expected);
    }

    [Test]
    public async Task AddApiServices_WhenTheModeIsUnknown_ShouldFailTheSettingsCheck()
    {
        var services = await AddApiServicesAsync("both");
        await using var provider = services.BuildServiceProvider();

        var act = () => provider.GetRequiredService<IOptions<FeaturesSettings>>().Value;

        act.Should().Throw<OptionsValidationException>().WithMessage($"*{ApiModeKey}*both*");
    }

    private static async Task<IServiceCollection> AddApiServicesAsync(string? mode)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [ApiModeKey] = mode,
                ["Features:DatabaseMode"] = "mysql",
                ["ConnectionStrings:MySql"] = "server=localhost; database=letstalk; user=root; password=test",
                ["EntityIds:Key"] = "registration-test-secret-of-32-characters",
                ["Kafka:Url"] = "127.0.0.1:9092",
                ["Topics:Notification"] = "test-notification-topic",
                ["Topics:LinkPreviewRequest"] = "test-link-preview-request-topic",
                ["Topics:ImageResizeRequest"] = "test-image-resize-request-topic",
                ["Topics:RemoveImageRequest"] = "test-remove-image-request-topic",
                ["Topics:SendEmailRequest"] = "test-send-email-request-topic",
                ["Email:SenderEmail"] = "noreply@example.com",
                ["Email:SenderName"] = "LetsTalk",
                ["Email:Server"] = "smtp.example.com",
                ["Email:Port"] = "587",
                ["Email:UserName"] = "test-user",
                ["Email:Password"] = "test-password",
            })
            .Build();
        var services = new ServiceCollection();

        await services.AddApiServices(configuration);

        return services;
    }
}

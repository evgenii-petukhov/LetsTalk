using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using LetsTalk.Server.Persistence.EntityFramework.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.API.Tests;

[TestFixture]
public class EntityIdRegistrationTests
{
    private const string KeyName = "EntityIds:Key";

    [TestCase(null)]
    [TestCase("too-short")]
    public async Task AddApiServices_WhenMySqlHasNoUsableKey_ShouldFailTheSettingsCheckAndNameIt(string? key)
    {
        var services = await AddApiServicesAsync(key);
        await using var provider = services.BuildServiceProvider();

        var act = () => provider.GetRequiredService<IOptions<EntityIdSettings>>().Value;

        act.Should().Throw<OptionsValidationException>().WithMessage($"*{KeyName}*");
    }

    [Test]
    public async Task AddApiServices_WhenMySql_ShouldRegisterTheCodecAndTheAccountIdFormat()
    {
        var services = await AddApiServicesAsync("registration-test-secret-of-32-characters");
        await using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IEntityIdCodec>().Should().BeOfType<EntityIdCodec>();
        provider.GetRequiredService<IAccountIdFormat>().Should().BeOfType<EntityAccountIdFormat>();
    }

    private static async Task<IServiceCollection> AddApiServicesAsync(string? key)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [KeyName] = key,
                ["Features:DatabaseMode"] = "mysql",
                ["ConnectionStrings:MySql"] = "server=localhost; database=letstalk; user=root; password=test",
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

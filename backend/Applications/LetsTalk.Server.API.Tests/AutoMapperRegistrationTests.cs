using AutoMapper;
using FluentAssertions;
using LetsTalk.Server.API.Core;
using LetsTalk.Server.Persistence.AgnosticServices;
using LetsTalk.Server.Persistence.CosmosDB.Services;
using LetsTalk.Server.Persistence.EntityFramework.Services;
using LetsTalk.Server.Persistence.MongoDB.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LetsTalk.Server.API.Tests;

[TestFixture]
public class AutoMapperRegistrationTests
{
    private const string DatabaseModeKey = "Features:DatabaseMode";

    [Test]
    public async Task AddApiServices_ShouldRegisterAutoMapperOnce()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [DatabaseModeKey] = "mysql",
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

        // Act
        await services.AddApiServices(configuration);

        // Assert
        services.Where(descriptor => descriptor.ServiceType == typeof(IMapper)).Should().ContainSingle();
    }

    [TestCase("mongodb", typeof(MongoDBServiceCollectionExtensions))]
    [TestCase("MongoDB", typeof(MongoDBServiceCollectionExtensions))]
    [TestCase("cosmosdb", typeof(CosmosDBServiceCollectionExtensions))]
    [TestCase("mysql", typeof(EntityFrameworkMySqlServiceCollectionExtensions))]
    [TestCase(null, typeof(EntityFrameworkMySqlServiceCollectionExtensions))]
    public void GetMappingProfilesAssembly_ShouldFollowTheDatabaseMode(string? databaseMode, Type expectedMarker)
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [DatabaseModeKey] = databaseMode })
            .Build();

        // Act
        var assembly = PersistenceAgnosticServiceCollectionExtensions.GetMappingProfilesAssembly(configuration);

        // Assert
        assembly.Should().BeSameAs(expectedMarker.Assembly);
    }
}

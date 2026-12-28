using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.FileStorage.Abstractions;
using LetsTalk.Server.FileStorage.Local.Services;
using LetsTalk.Server.FileStorage.Local.Services.Abstractions;
using LetsTalk.Server.FileStorage.Service.Abstractions;
using LetsTalk.Server.Models.Kafka;
using LetsTalk.Server.Persistence.Enums;
using MassTransit;
using Microsoft.Extensions.Options;
using Moq;

namespace LetsTalk.Server.FileStorage.Service.Tests;

[TestFixture]
public class RemoveImageRequestConsumerTests
{
    private const string ImageId = "image-to-remove";

    private string _basePath = null!;

    [SetUp]
    public void SetUp()
    {
        _basePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_basePath);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_basePath, recursive: true);
    }

    [Test]
    public async Task Consume_WhenRunTwice_ShouldSucceedBothTimes()
    {
        // Arrange
        var path = Path.Combine(_basePath, ImageId);
        await File.WriteAllTextAsync(path, "content");
        await File.WriteAllTextAsync(path + ".info", "{}");

        var pathProvider = new FileStoragePathProvider(
            Options.Create(new FileStorageSettings { BasePath = _basePath, ImageFolder = string.Empty }));
        var resolver = new Mock<IFileServiceResolver>();
        resolver
            .Setup(x => x.Resolve(FileStorageTypes.Local))
            .Returns(new FileService(Mock.Of<IFileNameGenerator>(), pathProvider));
        var consumer = new RemoveImageRequestConsumer(resolver.Object, Mock.Of<IImageStorageCacheManager>());
        var context = Mock.Of<ConsumeContext<RemoveImageRequest>>(x =>
            x.Message == new RemoveImageRequest { Id = ImageId, FileStorageTypeId = (int)FileStorageTypes.Local });

        // Act
        await consumer.Consume(context);
        var secondRun = () => consumer.Consume(context);

        // Assert
        await secondRun.Should().NotThrowAsync();
        Directory.GetFiles(_basePath).Should().BeEmpty();
    }
}

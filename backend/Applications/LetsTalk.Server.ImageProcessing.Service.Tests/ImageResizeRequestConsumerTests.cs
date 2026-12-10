using System.Net;
using FluentAssertions;
using LetsTalk.Server.API.RestClient;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.ImageProcessing.Utility.Abstractions;
using LetsTalk.Server.ImageProcessing.Utility.Abstractions.Models;
using LetsTalk.Server.Persistence.Enums;
using MassTransit;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using KafkaImageResizeRequest = LetsTalk.Server.Models.Kafka.ImageResizeRequest;

namespace LetsTalk.Server.ImageProcessing.Service.Tests;

[TestFixture]
public class ImageResizeRequestConsumerTests
{
    private const string ApiUrl = "https://api.example/";
    private const string Token = "secret-token";
    private const string MessageId = "message-1";
    private const string ImageId = "image-1";

    [Test]
    public async Task Consume_WhenTheApiAcceptsTheReport_ShouldLogOneInformationLineWithTheIdsAndNoToken()
    {
        // Arrange
        var logger = new CapturingLogger<ImageResizeRequestConsumer>();
        var consumer = CreateConsumer(HttpStatusCode.OK, logger);

        // Act
        await consumer.Consume(CreateContext());

        // Assert
        var entry = logger.Entries.Should().ContainSingle().Subject;
        entry.Level.Should().Be(LogLevel.Information);
        entry.Message.Should().Contain(MessageId).And.Contain(ImageId).And.NotContain(Token);
    }

    [Test]
    public async Task Consume_WhenTheApiRefusesTheReport_ShouldThrowAndLogNoSuccess()
    {
        // Arrange
        var logger = new CapturingLogger<ImageResizeRequestConsumer>();
        var consumer = CreateConsumer(HttpStatusCode.BadRequest, logger);

        // Act
        var act = () => consumer.Consume(CreateContext());

        // Assert
        await act.Should().ThrowAsync<ApiException>();
        logger.Entries.Should().BeEmpty();
    }

    private static ImageResizeRequestConsumer CreateConsumer(HttpStatusCode apiAnswer, ILogger<ImageResizeRequestConsumer> logger)
    {
        var imageProcessingService = new Mock<IImageProcessingService>();
        imageProcessingService
            .Setup(x => x.ProcessImageAsync(ImageId, It.IsAny<int>(), It.IsAny<int>(), It.IsAny<FileStorageTypes>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessImageResponse { Filename = "preview.webp", Width = 10, Height = 20 });

        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient(nameof(ImageResizeRequestConsumer)))
            .Returns(() => new HttpClient(new StubHandler(apiAnswer), false));

        return new ImageResizeRequestConsumer(
            imageProcessingService.Object,
            factory.Object,
            Options.Create(new ApplicationUrlSettings { Api = ApiUrl }),
            logger);
    }

    private static ConsumeContext<KafkaImageResizeRequest> CreateContext()
    {
        var context = new Mock<ConsumeContext<KafkaImageResizeRequest>>();
        context.SetupGet(x => x.Message).Returns(new KafkaImageResizeRequest
        {
            ImageId = ImageId,
            MessageId = MessageId,
            ChatId = "chat-1",
            Token = Token,
            MaxWidth = 100,
            MaxHeight = 100
        });
        context.SetupGet(x => x.CancellationToken).Returns(CancellationToken.None);
        return context.Object;
    }

    /// <summary>Keeps what the consumer logs, so a test can read it (the messages are made by the source generator).</summary>
    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}

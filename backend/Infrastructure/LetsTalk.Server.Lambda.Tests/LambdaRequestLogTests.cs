using Amazon.Lambda.Core;
using FluentAssertions;
using LetsTalk.Server.ImageProcessing.Utility.Abstractions.Models;
using Moq;
using LinkPreviewRequest = LetsTalk.Server.LinkPreview.Utility.Abstractions.Models.LinkPreviewRequest;

namespace LetsTalk.Server.Lambda.Tests;

// The first thing each Lambda does is to write the request to its log. The logger of these tests keeps that line and stops
// the handler with an exception, so nothing else runs: no download, no AWS call, no network (spec 006, plan D16)
[TestFixture]
public class LambdaRequestLogTests
{
    private const string Token = "secret-token-value";

    private sealed class StopAfterTheFirstLineException : Exception;

    [Test]
    public async Task ProcessImageAsync_ShouldLogTheRequestWithoutTheToken()
    {
        // Arrange
        var lines = new List<string>();
        var context = CreateContext(lines);
        var request = new ProcessImageRequest { FileName = "image-1", BucketName = "bucket-1", MessageId = "message-1", Token = Token };

        // Act
        var act = () => ImageProcessing.Lambda.ImageProcessingLambda.ProcessImageAsync(request, context);

        // Assert
        await act.Should().ThrowAsync<StopAfterTheFirstLineException>();
        AssertRequestLine(lines);
    }

    [Test]
    public async Task GenerateAsync_ShouldLogTheRequestWithoutTheToken()
    {
        // Arrange
        var lines = new List<string>();
        var context = CreateContext(lines);
        var request = new LinkPreviewRequest { Url = "https://page.example/article", MessageId = "message-1", Token = Token };

        // Act
        var act = () => LinkPreview.Lambda.LinkPreviewLambda.GenerateAsync(request, context);

        // Assert
        await act.Should().ThrowAsync<StopAfterTheFirstLineException>();
        AssertRequestLine(lines);
    }

    private static void AssertRequestLine(List<string> lines)
    {
        var line = lines.Should().ContainSingle().Subject;
        line.Should().StartWith("Request received:").And.Contain("message-1").And.NotContain(Token);
    }

    private static ILambdaContext CreateContext(List<string> lines)
    {
        var logger = new Mock<ILambdaLogger>();
        logger.Setup(x => x.LogLine(It.IsAny<string>())).Callback<string>(line =>
        {
            lines.Add(line);
            throw new StopAfterTheFirstLineException();
        });
        var context = new Mock<ILambdaContext>();
        context.SetupGet(x => x.Logger).Returns(logger.Object);
        return context.Object;
    }
}

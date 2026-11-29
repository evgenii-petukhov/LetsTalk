using FluentAssertions;
using LetsTalk.Server.ImageProcessing.Utility.Abstractions.Models;
using LetsTalk.Server.Logging.Abstractions;
using LinkPreviewRequest = LetsTalk.Server.LinkPreview.Utility.Abstractions.Models.LinkPreviewRequest;

namespace LetsTalk.Server.Lambda.Tests;

// The Lambdas write the request they were given to the log. It carries the background token that they send to the API,
// so the token must not reach CloudWatch (spec 006, plan D16)
[TestFixture]
public class RequestLogTests
{
    private const string Token = "secret-token-value";

    [Test]
    public void Describe_ForAnImageRequest_ShouldMaskTheTokenAndKeepTheOtherFields()
    {
        // Arrange
        var request = new ProcessImageRequest
        {
            FileName = "image-1",
            BucketName = "bucket-1",
            MaxWidth = 512,
            MessageId = "message-1",
            ChatId = "chat-1",
            Token = Token,
            ApiUrl = "https://api.example"
        };

        // Act
        var text = RequestLog.Describe(request);

        // Assert
        text.Should().NotContain(Token);
        text.Should().Contain("\"Token\":\"***\"")
            .And.Contain("image-1").And.Contain("bucket-1").And.Contain("512")
            .And.Contain("message-1").And.Contain("chat-1").And.Contain("https://api.example");
    }

    [Test]
    public void Describe_ForALinkRequest_ShouldMaskTheTokenAndKeepTheOtherFields()
    {
        // Arrange
        var request = new LinkPreviewRequest
        {
            Url = "https://page.example/article",
            MessageId = "message-1",
            ChatId = "chat-1",
            Token = Token,
            ApiUrl = "https://api.example"
        };

        // Act
        var text = RequestLog.Describe(request);

        // Assert
        text.Should().NotContain(Token);
        text.Should().Contain("\"Token\":\"***\"")
            .And.Contain("https://page.example/article").And.Contain("message-1").And.Contain("chat-1");
    }

    [Test]
    public void Describe_WhenThereIsNoToken_ShouldKeepItNull()
    {
        // Arrange: the log still shows whether a token was sent
        var request = new LinkPreviewRequest { Url = "https://page.example/article", Token = null };

        // Act
        var text = RequestLog.Describe(request);

        // Assert
        text.Should().Contain("\"Token\":null").And.NotContain("***");
    }
}

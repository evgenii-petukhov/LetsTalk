using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Email;
using LetsTalk.Server.Models.Dtos;
using LetsTalk.Server.Models.Kafka;
using LetsTalk.Server.Notifications.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace LetsTalk.Server.Notifications.Tests;

[TestFixture]
public class OfflineMessageEmailerTests
{
    private const string RecipientId = "recipient-1";
    private const string Address = "reader@example.com";
    private const string SenderName = "Anna Smith";
    private const string Text = "See you at six";
    private const string AppUrl = "https://app.example.com";

    private ConnectionManager _connections;
    private Mock<IEmailQueue> _queueMock;
    private ListLogger _logger;
    private OfflineMessageEmailer _emailer;

    [SetUp]
    public void SetUp()
    {
        _connections = new ConnectionManager();
        _queueMock = new Mock<IEmailQueue>();
        _logger = new ListLogger();
        _emailer = Create(AppUrl);
    }

    [Test]
    public async Task TryQueueAsync_WhenTheRecipientIsNotConnected_ShouldQueueOneEmail()
    {
        // Act
        await _emailer.TryQueueAsync(Notification(), CancellationToken.None);

        // Assert
        _queueMock.Verify(
            x => x.EnqueueAsync(
                It.Is<EmailMessage>(m => m.Address == Address
                    && m.Subject == "New message from Anna Smith"
                    && m.PlainText.Contains(Text)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task TryQueueAsync_WhenTheAppUrlIsConfigured_ShouldLinkTheEmailToTheApp()
    {
        // Act
        await _emailer.TryQueueAsync(Notification(), CancellationToken.None);

        // Assert
        _queueMock.Verify(
            x => x.EnqueueAsync(
                It.Is<EmailMessage>(m => m.Html.Contains("<a href=\"https://app.example.com/\">LetsTalk</a>")
                    && m.PlainText.Contains("https://app.example.com/")),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task TryQueueAsync_WhenNoAppUrlIsConfigured_ShouldQueueTheEmailWithoutALink()
    {
        // Arrange
        var emailer = Create(null);

        // Act
        await emailer.TryQueueAsync(Notification(), CancellationToken.None);

        // Assert
        _queueMock.Verify(
            x => x.EnqueueAsync(It.Is<EmailMessage>(m => !m.Html.Contains("href")), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task TryQueueAsync_WhenTheMessageHasAPicture_ShouldQueueAnEmailAboutAPicture()
    {
        // Arrange
        var notification = Notification(text: string.Empty, image: new ImageDto());

        // Act
        await _emailer.TryQueueAsync(notification, CancellationToken.None);

        // Assert
        _queueMock.Verify(
            x => x.EnqueueAsync(It.Is<EmailMessage>(m => m.Subject == "New picture from Anna Smith"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task TryQueueAsync_WhenTheRecipientHasAnOpenConnection_ShouldQueueNothing()
    {
        // Arrange
        _connections.AddConnectionId(RecipientId, "connection-1");

        // Act
        await _emailer.TryQueueAsync(Notification(), CancellationToken.None);

        // Assert
        _queueMock.VerifyNoOtherCalls();
    }

    [Test]
    public async Task TryQueueAsync_WhenTheLastConnectionWasClosed_ShouldQueueTheEmail()
    {
        // Arrange
        _connections.AddConnectionId(RecipientId, "connection-1");
        _connections.RemoveConnectionId("connection-1");

        // Act
        await _emailer.TryQueueAsync(Notification(), CancellationToken.None);

        // Assert
        _queueMock.Verify(x => x.EnqueueAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public async Task TryQueueAsync_WhenTheNotificationCarriesNoAddress_ShouldQueueNothing(string? address)
    {
        // Act
        await _emailer.TryQueueAsync(Notification(address: address), CancellationToken.None);

        // Assert
        _queueMock.VerifyNoOtherCalls();
    }

    [Test]
    public async Task TryQueueAsync_WhenTheNotificationCarriesNoMessage_ShouldQueueNothing()
    {
        // Arrange
        var notification = Notification();
        notification.Message = null;

        // Act
        await _emailer.TryQueueAsync(notification, CancellationToken.None);

        // Assert
        _queueMock.VerifyNoOtherCalls();
    }

    [Test]
    public async Task TryQueueAsync_WhenTheQueueIsFull_ShouldNotThrowAndLogOnlyTheExceptionType()
    {
        // Arrange
        _queueMock
            .Setup(x => x.EnqueueAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new EmailQueueFullException($"full for {Address}"));

        // Act
        var act = () => _emailer.TryQueueAsync(Notification(), CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
        var entry = _logger.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogLevel.Warning);
        entry.Text.Should().Contain(nameof(EmailQueueFullException));
        AssertNoPrivateData(entry.Text);
        entry.HasException.Should().BeFalse();
    }

    [Test]
    public async Task TryQueueAsync_WhenTheQueueFailsOtherwise_ShouldNotThrowAndLogOnlyTheExceptionType()
    {
        // Arrange
        _queueMock
            .Setup(x => x.EnqueueAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException($"failed for {SenderName}"));

        // Act
        var act = () => _emailer.TryQueueAsync(Notification(), CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
        _logger.Entries.Single().Text.Should().Contain(nameof(InvalidOperationException));
        AssertNoPrivateData(_logger.Entries.Single().Text);
    }

    [Test]
    public async Task TryQueueAsync_WhenTheEmailIsQueued_ShouldLogWithoutAddressNameOrText()
    {
        // Act
        await _emailer.TryQueueAsync(Notification(), CancellationToken.None);

        // Assert
        _logger.Entries.Should().NotBeEmpty();
        _logger.Entries.Should().OnlyContain(x => x.Level <= LogLevel.Information);
        _logger.Entries.ForEach(x => AssertNoPrivateData(x.Text));
    }

    [Test]
    public void TryQueueAsync_WhenCancelled_ShouldNotSwallowTheCancellation()
    {
        // Arrange
        _queueMock
            .Setup(x => x.EnqueueAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        // Act & Assert
        Assert.ThrowsAsync<OperationCanceledException>(
            () => _emailer.TryQueueAsync(Notification(), CancellationToken.None));
    }

    private OfflineMessageEmailer Create(string? appUrl) => new(
        _connections,
        _queueMock.Object,
        Options.Create(new ApplicationUrlSettings { Frontend = appUrl }),
        _logger);

    private static void AssertNoPrivateData(string text) =>
        text.Should().NotContain(Address).And.NotContain("Anna").And.NotContain(Text).And.NotContain(RecipientId);

    private static Notification Notification(string? address = Address, string text = Text, ImageDto? image = null) => new()
    {
        RecipientId = RecipientId,
        RecipientEmail = address,
        SenderName = SenderName,
        Message = new MessageDto { Id = "m-1", ChatId = "c-1", Text = text, Image = image }
    };

    private sealed class ListLogger : ILogger<OfflineMessageEmailer>
    {
        public List<(LogLevel Level, string Text, bool HasException)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception), exception is not null));
    }
}

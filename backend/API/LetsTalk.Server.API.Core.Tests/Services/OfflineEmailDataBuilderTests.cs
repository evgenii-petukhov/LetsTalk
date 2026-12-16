using FluentAssertions;
using LetsTalk.Server.API.Core.Services;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using LetsTalk.Server.Persistence.AgnosticServices.Models;
using Microsoft.Extensions.Logging;
using Moq;

namespace LetsTalk.Server.API.Core.Tests.Services;

[TestFixture]
public class OfflineEmailDataBuilderTests
{
    private const string RecipientId = "recipient-1";
    private const string OtherRecipientId = "recipient-2";
    private const string SenderId = "sender-1";
    private const string ChatId = "chat-1";
    private const string RecipientEmail = "recipient@example.com";

    private Mock<IChatAgnosticService> _chatServiceMock;
    private Mock<IProfileAgnosticService> _profileServiceMock;
    private ListLogger _logger;
    private OfflineEmailDataBuilder _builder;

    [SetUp]
    public void SetUp()
    {
        _chatServiceMock = new Mock<IChatAgnosticService>();
        _profileServiceMock = new Mock<IProfileAgnosticService>();
        _logger = new ListLogger();

        SetupRecipient(RecipientId, RecipientEmail);
        SetupSender("Anna", "Smith");
        SetupUnreadCount(RecipientId, 1);

        _builder = new OfflineEmailDataBuilder(_chatServiceMock.Object, _profileServiceMock.Object, _logger);
    }

    [Test]
    public async Task BuildAsync_WhenTheMessageIsTheFirstUnreadOfItsChat_ShouldReturnTheAddressAndTheSenderName()
    {
        // Act
        var result = await _builder.BuildAsync(RecipientId, SenderId, ChatId, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.RecipientEmail.Should().Be(RecipientEmail);
        result.SenderName.Should().Be("Anna Smith");
    }

    [Test]
    public async Task BuildAsync_ShouldCountTheUnreadMessagesOfThatChatOnly()
    {
        // Arrange
        var cancellationToken = new CancellationTokenSource().Token;

        // Act
        await _builder.BuildAsync(RecipientId, SenderId, ChatId, cancellationToken);

        // Assert
        _chatServiceMock.Verify(x => x.GetUnreadCountAsync(ChatId, RecipientId, cancellationToken), Times.Once);
        _chatServiceMock.Verify(x => x.GetChatsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestCase(2)]
    [TestCase(0)]
    public async Task BuildAsync_WhenTheChatHasAnotherUnreadCount_ShouldReturnNullWithoutReadingTheSender(int unread)
    {
        // Arrange
        SetupUnreadCount(RecipientId, unread);

        // Act
        var result = await _builder.BuildAsync(RecipientId, SenderId, ChatId, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        _profileServiceMock.Verify(x => x.GetByIdAsync(SenderId, It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task BuildAsync_WhenTheProfileHasNoAddress_ShouldReturnNullAndCountNothing(string? email)
    {
        // Arrange
        SetupRecipient(RecipientId, email);

        // Act
        var result = await _builder.BuildAsync(RecipientId, SenderId, ChatId, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        _chatServiceMock.Verify(
            x => x.GetUnreadCountAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task BuildAsync_WhenAskedForSeveralRecipients_ShouldReadTheSenderOnce()
    {
        // Arrange
        SetupRecipient(OtherRecipientId, "other@example.com");
        SetupUnreadCount(OtherRecipientId, 1);

        // Act
        await _builder.BuildAsync(RecipientId, SenderId, ChatId, CancellationToken.None);
        await _builder.BuildAsync(OtherRecipientId, SenderId, ChatId, CancellationToken.None);

        // Assert
        _profileServiceMock.Verify(x => x.GetByIdAsync(SenderId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestCase("Anna", null, "Anna")]
    [TestCase(null, "Smith", "Smith")]
    [TestCase("  Anna ", " Smith  ", "Anna Smith")]
    [TestCase(null, null, "")]
    public async Task BuildAsync_ShouldComposeTheSenderNameFromTheNamesWithoutOuterSpaces(
        string? first, string? last, string expected)
    {
        // Arrange
        SetupSender(first, last);

        // Act
        var result = await _builder.BuildAsync(RecipientId, SenderId, ChatId, CancellationToken.None);

        // Assert
        result!.SenderName.Should().Be(expected);
    }

    [Test]
    public async Task BuildAsync_WhenAReadFails_ShouldReturnNullAndLogOnlyTheExceptionType()
    {
        // Arrange
        _chatServiceMock
            .Setup(x => x.GetUnreadCountAsync(ChatId, RecipientId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException($"failed for {RecipientEmail} and Anna Smith"));

        // Act
        var result = await _builder.BuildAsync(RecipientId, SenderId, ChatId, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        var entry = _logger.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogLevel.Warning);
        entry.Text.Should().Contain(nameof(InvalidOperationException));
        entry.Text.Should().NotContain(RecipientEmail).And.NotContain("Anna").And.NotContain(RecipientId);
        entry.HasException.Should().BeFalse();
    }

    [Test]
    public void BuildAsync_WhenCancelled_ShouldNotSwallowTheCancellation()
    {
        // Arrange
        _chatServiceMock
            .Setup(x => x.GetUnreadCountAsync(ChatId, RecipientId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        // Act & Assert
        Assert.ThrowsAsync<OperationCanceledException>(
            () => _builder.BuildAsync(RecipientId, SenderId, ChatId, CancellationToken.None));
    }

    private void SetupRecipient(string id, string? email) =>
        _profileServiceMock
            .Setup(x => x.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProfileServiceModel { Id = id, Email = email });

    private void SetupSender(string? first, string? last) =>
        _profileServiceMock
            .Setup(x => x.GetByIdAsync(SenderId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProfileServiceModel { Id = SenderId, FirstName = first, LastName = last });

    private void SetupUnreadCount(string recipientId, int count) =>
        _chatServiceMock
            .Setup(x => x.GetUnreadCountAsync(ChatId, recipientId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(count);

    private sealed class ListLogger : ILogger<OfflineEmailDataBuilder>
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

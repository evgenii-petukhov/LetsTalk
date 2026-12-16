using FluentAssertions;
using LetsTalk.Server.API.Core.Services;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using LetsTalk.Server.Persistence.AgnosticServices.Models;
using Microsoft.Extensions.Logging;
using Moq;

namespace LetsTalk.Server.API.Core.Tests.Services;

[TestFixture]
public class UnreadDigestBuilderTests
{
    private const string RecipientId = "recipient-1";
    private const string ChatId = "chat-1";
    private const string OtherChatId = "chat-2";
    private const string RecipientEmail = "recipient@example.com";
    private const string SenderId = "sender-1";
    private const int MaxChats = 10;

    private Mock<IChatAgnosticService> _chatServiceMock;
    private Mock<IMessageAgnosticService> _messageServiceMock;
    private Mock<IProfileAgnosticService> _profileServiceMock;
    private ListLogger _logger;
    private UnreadDigestBuilder _builder;

    [SetUp]
    public void SetUp()
    {
        _chatServiceMock = new Mock<IChatAgnosticService>();
        _messageServiceMock = new Mock<IMessageAgnosticService>();
        _profileServiceMock = new Mock<IProfileAgnosticService>();
        _profileServiceMock
            .Setup(x => x.GetByIdAsync(RecipientId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProfileServiceModel { Id = RecipientId, Email = RecipientEmail });

        _logger = new ListLogger();
        _builder = new UnreadDigestBuilder(
            _chatServiceMock.Object,
            _messageServiceMock.Object,
            _profileServiceMock.Object,
            _logger);
    }

    [Test]
    public async Task BuildAsync_WhenTheMessageIsTheFirstUnreadOfItsChat_ShouldReturnTheAddressAndTheChat()
    {
        // Arrange
        SetupChats(Chat(ChatId, "Anna Smith", unread: 1, date: 100));
        SetupLatestMessage(ChatId, SenderId, "Hello");
        SetupSender(SenderId, "Anna", "Smith");

        // Act
        var result = await _builder.BuildAsync(RecipientId, ChatId, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.RecipientEmail.Should().Be(RecipientEmail);
        result.Chats.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            ChatName = "Anna Smith",
            UnreadCount = 1,
            SenderName = "Anna Smith",
            Text = "Hello",
            HasImage = false,
            LastMessageDate = 100L
        });
    }

    [Test]
    public async Task BuildAsync_WhenSeveralChatsAreUnread_ShouldListThemNewestFirstEachWithItsLatestMessage()
    {
        // Arrange
        SetupChats(
            Chat(ChatId, "Anna", unread: 1, date: 200),
            Chat(OtherChatId, "Bob", unread: 4, date: 300),
            Chat("chat-3", "Carl", unread: 0, date: 400));
        SetupLatestMessage(ChatId, "s-anna", "Newest from Anna");
        SetupLatestMessage(OtherChatId, "s-bob", "Newest from Bob");
        SetupSender("s-anna", "Anna", "A");
        SetupSender("s-bob", "Bob", "B");

        // Act
        var result = await _builder.BuildAsync(RecipientId, ChatId, CancellationToken.None);

        // Assert
        result!.Chats.Select(x => x.ChatName).Should().Equal("Bob", "Anna");
        result.Chats[0].UnreadCount.Should().Be(4);
        result.Chats[0].Text.Should().Be("Newest from Bob");
    }

    [Test]
    public async Task BuildAsync_WhenMoreThanTenChatsAreUnread_ShouldListTheTenNewest()
    {
        // Arrange
        var chats = Enumerable.Range(1, MaxChats + 2)
            .Select(i => Chat($"c-{i}", $"Chat {i}", unread: i == MaxChats + 2 ? 1 : 2, date: i))
            .ToArray();
        SetupChats(chats);
        foreach (var chat in chats)
        {
            SetupLatestMessage(chat.Id!, SenderId, "text");
        }
        SetupSender(SenderId, "Anna", "Smith");

        // Act
        var result = await _builder.BuildAsync(RecipientId, $"c-{MaxChats + 2}", CancellationToken.None);

        // Assert
        result!.Chats.Should().HaveCount(MaxChats);
        result.Chats[0].ChatName.Should().Be($"Chat {MaxChats + 2}");
        result.Chats.Select(x => x.LastMessageDate).Should().BeInDescendingOrder();
    }

    [TestCase(2)]
    [TestCase(0)]
    public async Task BuildAsync_WhenTheChatHasAnotherUnreadCount_ShouldReturnNullAndReadNothingElse(int unread)
    {
        // Arrange
        SetupChats(Chat(ChatId, "Anna", unread: unread, date: 100));

        // Act
        var result = await _builder.BuildAsync(RecipientId, ChatId, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        _profileServiceMock.Verify(x => x.GetByIdAsync(RecipientId, It.IsAny<CancellationToken>()), Times.Once);
        _profileServiceMock.VerifyNoOtherCalls();
        _messageServiceMock.VerifyNoOtherCalls();
    }

    [Test]
    public async Task BuildAsync_WhenTheChatIsNotInTheList_ShouldReturnNull()
    {
        // Arrange
        SetupChats(Chat(OtherChatId, "Bob", unread: 1, date: 100));

        // Act
        var result = await _builder.BuildAsync(RecipientId, ChatId, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        _messageServiceMock.VerifyNoOtherCalls();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task BuildAsync_WhenTheProfileHasNoAddress_ShouldReturnNullAndReadNoChatsAndNoMessages(string? email)
    {
        // Arrange
        SetupChats(Chat(ChatId, "Anna", unread: 1, date: 100));
        _profileServiceMock
            .Setup(x => x.GetByIdAsync(RecipientId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProfileServiceModel { Id = RecipientId, Email = email });

        // Act
        var result = await _builder.BuildAsync(RecipientId, ChatId, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        _chatServiceMock.Verify(x => x.GetChatsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _messageServiceMock.VerifyNoOtherCalls();
    }

    [Test]
    public async Task BuildAsync_WhenTheLatestMessageIsAPictureWithoutText_ShouldFlagThePicture()
    {
        // Arrange
        SetupChats(Chat(ChatId, "Anna", unread: 1, date: 100));
        _messageServiceMock
            .Setup(x => x.GetPagedAsync(ChatId, 0, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new MessageServiceModel { SenderId = SenderId, Text = string.Empty, Image = new ImageServiceModel() }]);
        SetupSender(SenderId, "Anna", "Smith");

        // Act
        var result = await _builder.BuildAsync(RecipientId, ChatId, CancellationToken.None);

        // Assert
        var chat = result!.Chats.Single();
        chat.HasImage.Should().BeTrue();
        chat.Text.Should().BeEmpty();
    }

    [Test]
    public async Task BuildAsync_WhenTheSameSenderWroteInTwoChats_ShouldReadTheirProfileOnce()
    {
        // Arrange
        SetupChats(
            Chat(ChatId, "Anna", unread: 1, date: 100),
            Chat(OtherChatId, "Group", unread: 3, date: 200));
        SetupLatestMessage(ChatId, SenderId, "one");
        SetupLatestMessage(OtherChatId, SenderId, "two");
        SetupSender(SenderId, "Anna", "Smith");

        // Act
        await _builder.BuildAsync(RecipientId, ChatId, CancellationToken.None);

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
        SetupChats(Chat(ChatId, "Chat", unread: 1, date: 100));
        SetupLatestMessage(ChatId, SenderId, "text");
        SetupSender(SenderId, first, last);

        // Act
        var result = await _builder.BuildAsync(RecipientId, ChatId, CancellationToken.None);

        // Assert
        result!.Chats.Single().SenderName.Should().Be(expected);
    }

    [Test]
    public async Task BuildAsync_WhenAReadFails_ShouldReturnNullAndLogOnlyTheExceptionType()
    {
        // Arrange
        SetupChats(Chat(ChatId, "Anna Smith", unread: 1, date: 100));
        _messageServiceMock
            .Setup(x => x.GetPagedAsync(ChatId, 0, 1, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException($"failed for {RecipientEmail} and Anna Smith"));

        // Act
        var result = await _builder.BuildAsync(RecipientId, ChatId, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        _logger.Entries.Should().ContainSingle().Which.Level.Should().Be(LogLevel.Warning);
        var text = _logger.Entries.Single().Text;
        text.Should().Contain(nameof(InvalidOperationException));
        text.Should().NotContain(RecipientEmail).And.NotContain("Anna").And.NotContain(RecipientId);
        _logger.Entries.Single().HasException.Should().BeFalse();
    }

    [Test]
    public void BuildAsync_WhenCancelled_ShouldNotSwallowTheCancellation()
    {
        // Arrange
        SetupChats(Chat(ChatId, "Anna", unread: 1, date: 100));
        _messageServiceMock
            .Setup(x => x.GetPagedAsync(ChatId, 0, 1, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        // Act & Assert
        Assert.ThrowsAsync<OperationCanceledException>(
            () => _builder.BuildAsync(RecipientId, ChatId, CancellationToken.None));
    }

    private static ChatServiceModel Chat(string id, string name, int unread, long date) => new()
    {
        Id = id,
        ChatName = name,
        UnreadCount = unread,
        LastMessageDate = date
    };

    private void SetupChats(params ChatServiceModel[] chats) =>
        _chatServiceMock
            .Setup(x => x.GetChatsAsync(RecipientId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([.. chats]);

    private void SetupLatestMessage(string chatId, string senderId, string text) =>
        _messageServiceMock
            .Setup(x => x.GetPagedAsync(chatId, 0, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new MessageServiceModel { SenderId = senderId, Text = text }]);

    private void SetupSender(string id, string? first, string? last) =>
        _profileServiceMock
            .Setup(x => x.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProfileServiceModel { Id = id, FirstName = first, LastName = last });

    private sealed class ListLogger : ILogger<UnreadDigestBuilder>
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

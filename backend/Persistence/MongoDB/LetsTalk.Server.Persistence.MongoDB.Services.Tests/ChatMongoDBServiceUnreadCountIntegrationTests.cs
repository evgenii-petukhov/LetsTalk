using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.DateHelpers;
using LetsTalk.Server.Persistence.MongoDB.Models;
using LetsTalk.Server.Persistence.MongoDB.Repository;
using Microsoft.Extensions.Options;
using Mongo2Go;
using MongoDB.Driver;
using Moq;
using LetsTalk.Server.Persistence.MongoDB.Repository.Abstractions;

namespace LetsTalk.Server.Persistence.MongoDB.Services.Tests;

/// <summary>The unread count of one chat (spec 011, FR-011) follows the rule of the chat list, limited to one chat.</summary>
[TestFixture]
public class ChatMongoDBServiceUnreadCountIntegrationTests
{
    private const string NeilId = "507f1f77bcf86cd799439011";
    private const string BobId = "507f1f77bcf86cd799439012";
    private const string RickId = "507f1f77bcf86cd799439013";

    private MongoDbRunner _runner;
    private IMongoCollection<Chat> _chatCollection;
    private IMongoCollection<Message> _messageCollection;
    private IMongoCollection<ChatMessageStatus> _chatMessageStatusCollection;
    private ChatMongoDBService _service;
    private long _clock;

    [SetUp]
    public void SetUp()
    {
        _runner = MongoDbRunner.Start();
        var client = new MongoClient(_runner.ConnectionString);
        var database = client.GetDatabase("LetsTalk");
        _chatCollection = database.GetCollection<Chat>(nameof(Chat));
        _messageCollection = database.GetCollection<Message>(nameof(Message));
        _chatMessageStatusCollection = database.GetCollection<ChatMessageStatus>(nameof(ChatMessageStatus));

        var chatRepository = new ChatRepository(client, Options.Create(new MongoDBSettings { DatabaseName = "LetsTalk" }));
        _service = new ChatMongoDBService(chatRepository, Mock.Of<IAccountRepository>());
        _clock = DateHelper.GetUnixTimestamp() - 600;
    }

    [TearDown]
    public void TearDown()
    {
        _runner.Dispose();
    }

    [Test]
    public async Task GetUnreadCountAsync_WhenNothingWasRead_ShouldCountTheMessagesOfOthers()
    {
        // Arrange
        var chat = InsertChat(NeilId, BobId);
        InsertMessage(chat, NeilId);
        InsertMessage(chat, BobId);
        InsertMessage(chat, BobId);

        // Act
        var forNeil = await _service.GetUnreadCountAsync(chat.Id!, NeilId);
        var forBob = await _service.GetUnreadCountAsync(chat.Id!, BobId);

        // Assert
        forNeil.Should().Be(2);
        forBob.Should().Be(1);
    }

    [Test]
    public async Task GetUnreadCountAsync_WhenSomeWereRead_ShouldCountOnlyTheLaterMessagesOfOthers()
    {
        // Arrange
        var chat = InsertChat(NeilId, BobId);
        InsertMessage(chat, NeilId);
        var hiNeil = InsertMessage(chat, BobId);
        InsertMessage(chat, NeilId);
        var fine = InsertMessage(chat, BobId);
        InsertMessage(chat, BobId);
        InsertStatus(chat, NeilId, hiNeil);
        InsertStatus(chat, NeilId, fine);

        // Act
        var result = await _service.GetUnreadCountAsync(chat.Id!, NeilId);

        // Assert
        result.Should().Be(1);
    }

    [Test]
    public async Task GetUnreadCountAsync_WhenTheLastMessageOfOthersWasRead_ShouldReturnZero()
    {
        // Arrange
        var chat = InsertChat(NeilId, RickId);
        var hiNeil = InsertMessage(chat, RickId);
        InsertMessage(chat, NeilId);
        InsertStatus(chat, NeilId, hiNeil);

        // Act
        var result = await _service.GetUnreadCountAsync(chat.Id!, NeilId);

        // Assert
        result.Should().Be(0);
    }

    [Test]
    public async Task GetUnreadCountAsync_ShouldIgnoreTheMessagesAndTheReadStateOfOtherChats()
    {
        // Arrange
        var neilWithBob = InsertChat(NeilId, BobId);
        var neilWithRick = InsertChat(NeilId, RickId);
        InsertMessage(neilWithBob, BobId);
        var rickMessage = InsertMessage(neilWithRick, RickId);
        InsertStatus(neilWithRick, NeilId, rickMessage);

        // Act
        var result = await _service.GetUnreadCountAsync(neilWithBob.Id!, NeilId);

        // Assert
        result.Should().Be(1);
    }

    [Test]
    public async Task GetUnreadCountAsync_WhenTheChatHasNoMessages_ShouldReturnZero()
    {
        // Arrange
        var chat = InsertChat(NeilId, BobId);

        // Act
        var result = await _service.GetUnreadCountAsync(chat.Id!, NeilId);

        // Assert
        result.Should().Be(0);
    }

    private Chat InsertChat(string firstAccountId, string secondAccountId)
    {
        var chat = new Chat { AccountIds = [firstAccountId, secondAccountId], IsIndividual = true };
        _chatCollection.InsertOne(chat);

        return chat;
    }

    private Message InsertMessage(Chat chat, string senderId)
    {
        var message = new Message
        {
            SenderId = senderId,
            ChatId = chat.Id,
            Text = "text",
            TextHtml = "<p>text</p>",
            DateCreatedUnix = ++_clock
        };
        _messageCollection.InsertOne(message);

        return message;
    }

    private void InsertStatus(Chat chat, string accountId, Message message) =>
        _chatMessageStatusCollection.InsertOne(new ChatMessageStatus
        {
            ChatId = chat.Id,
            AccountId = accountId,
            MessageId = message.Id,
            DateReadUnix = ++_clock
        });
}

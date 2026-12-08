using FluentAssertions;
using LetsTalk.Server.API.Core.Features.Account.Queries.GetAccounts;
using LetsTalk.Server.API.Core.Features.Chat.Queries.GetChats;
using LetsTalk.Server.API.Core.Features.Message.Queries.GetMessages;
using LetsTalk.Server.API.Core.Features.Profile.Queries.GetProfile;
using LetsTalk.Server.API.Core.Features.VideoCall.Queries.GetCallSettings;
using LetsTalk.Server.Models.Dtos;
using MediatR;
using Moq;

namespace LetsTalk.Server.API.Tests.GraphQL;

[TestFixture]
public class GraphQLQueryTests
{
    private const string ChatId = "chat-1";
    private const long Timestamp = 1_796_000_000_000;

    private GraphQLTestHost _host = null!;

    [SetUp]
    public async Task SetUp() => _host = await GraphQLTestHost.StartAsync();

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task Accounts_WhenQueried_ShouldSendGetAccountsQueryOfTheCaller()
    {
        // Arrange
        Returns<GetAccountsQuery, List<AccountDto>>(
            [new() { Id = "2", AccountTypeId = 1, Image = new() { Id = "i", FileStorageTypeId = 1 } }]);

        // Act
        var response = await _host.ExecuteAsync(
            "{ accounts { id accountTypeId photoUrl firstName lastName image { id fileStorageTypeId } } }");

        // Assert
        response.HasErrors.Should().BeFalse(response.Body);
        response.Data.GetProperty("accounts")[0].GetProperty("id").GetString().Should().Be("2");
        VerifySent(new GetAccountsQuery(GraphQLTestHost.AccountId));
    }

    [Test]
    public async Task Chats_WhenQueried_ShouldSendGetChatsQueryAndReturnLongDatesAsNumbers()
    {
        // Arrange
        Returns<GetChatsQuery, List<ChatDto>>([new() { Id = ChatId, LastMessageDate = Timestamp, AccountIds = ["2"] }]);

        // Act
        var response = await _host.ExecuteAsync(
            "{ chats { id accountTypeId photoUrl chatName unreadCount lastMessageDate lastMessageId " +
            "image { id fileStorageTypeId } isIndividual accountIds } }");

        // Assert
        response.HasErrors.Should().BeFalse(response.Body);
        response.Data.GetProperty("chats")[0].GetProperty("lastMessageDate").GetInt64().Should().Be(Timestamp);
        VerifySent(new GetChatsQuery(GraphQLTestHost.AccountId));
    }

    [TestCase("", 0)]
    [TestCase(", page: 3", 3)]
    public async Task Messages_WhenQueried_ShouldSendGetMessagesQueryWithTheConfiguredPageSize(string argument, int page)
    {
        // Arrange
        Returns<GetMessagesQuery, List<MessageDto>>([new() { Id = "m", Created = Timestamp, IsMine = true }]);

        // Act
        var response = await _host.ExecuteAsync(
            $"{{ messages(chatId: \"{ChatId}\"{argument}) {{ id text textHtml chatId isMine created emojisOnly emojiCount " +
            "linkPreview { messageId chatId title imageUrl url } image { id fileStorageTypeId } " +
            "imagePreview { messageId id chatId width height fileStorageTypeId } } }");

        // Assert
        response.HasErrors.Should().BeFalse(response.Body);
        response.Data.GetProperty("messages")[0].GetProperty("created").GetInt64().Should().Be(Timestamp);
        VerifySent(new GetMessagesQuery(GraphQLTestHost.AccountId, ChatId, page, GraphQLTestHost.MessagesPerPage));
    }

    [Test]
    public async Task Profile_WhenQueried_ShouldSendGetProfileQueryOfTheCaller()
    {
        // Arrange
        Returns<GetProfileQuery, ProfileDto>(new() { Id = GraphQLTestHost.AccountId, Email = "a@example.com" });

        // Act
        var response = await _host.ExecuteAsync(
            "{ profile { id photoUrl firstName lastName email image { id fileStorageTypeId } } }");

        // Assert
        response.HasErrors.Should().BeFalse(response.Body);
        response.Data.GetProperty("profile").GetProperty("email").GetString().Should().Be("a@example.com");
        VerifySent(new GetProfileQuery(GraphQLTestHost.AccountId));
    }

    [Test]
    public async Task CallSettings_WhenQueried_ShouldSendGetCallSettingsQuery()
    {
        // Arrange
        Returns<GetCallSettingsQuery, CallSettingsDto>(new() { IceServerConfiguration = "ice" });

        // Act
        var response = await _host.ExecuteAsync("{ callSettings { iceServerConfiguration } }");

        // Assert
        response.HasErrors.Should().BeFalse(response.Body);
        response.Data.GetProperty("callSettings").GetProperty("iceServerConfiguration").GetString().Should().Be("ice");
        VerifySent(new GetCallSettingsQuery());
    }

    private void Returns<TRequest, TResponse>(TResponse response)
        where TRequest : IRequest<TResponse> =>
        _host.Mediator
            .Setup(x => x.Send(It.Is<IRequest<TResponse>>(r => r is TRequest), It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);

    private void VerifySent<TResponse>(IRequest<TResponse> expected) =>
        _host.Mediator.Verify(x => x.Send(expected, It.IsAny<CancellationToken>()), Times.Once);
}

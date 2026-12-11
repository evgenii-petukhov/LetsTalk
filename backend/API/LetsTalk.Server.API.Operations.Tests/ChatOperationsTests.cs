using FluentAssertions;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Core.Features.Chat.Queries.GetChats;
using LetsTalk.Server.API.Models.Chat;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.Operations.Tests;

[TestFixture]
public class ChatOperationsTests
{
    private const string OtherAccountId = "2";

    private OperationsFixture _fixture = null!;
    private ChatOperations _operations = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new OperationsFixture();
        _operations = new ChatOperations(_fixture.Mediator.Object);
    }

    [Test]
    public async Task GetChatsAsync_WhenCalled_ShouldSendGetChatsQueryOfTheAccount()
    {
        // Arrange
        List<ChatDto> chats = [new() { Id = OperationsFixture.ChatId }];
        _fixture.Returns(chats);

        // Act
        var result = await _operations.GetChatsAsync(OperationsFixture.AccountId, CancellationToken.None);

        // Assert
        result.Should().BeSameAs(chats);
        _fixture.ShouldHaveSent(new GetChatsQuery(OperationsFixture.AccountId));
    }

    [Test]
    public async Task CreateIndividualChatAsync_WhenValid_ShouldSendTheCommandWithTheAccountAsInviting()
    {
        // Arrange
        var chat = new ChatDtoBase { Id = OperationsFixture.ChatId };
        _fixture.Returns(new CreateIndividualChatResponse { Dto = chat });

        // Act
        var result = await _operations.CreateIndividualChatAsync(
            OperationsFixture.AccountId,
            new CreateIndividualChatRequest { AccountId = OtherAccountId },
            CancellationToken.None);

        // Assert
        result.Should().BeSameAs(chat);
        _fixture.ShouldHaveSent(new CreateIndividualChatCommand(OperationsFixture.AccountId, OtherAccountId));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("0")]
    public Task CreateIndividualChatAsync_WhenTheAccountIsInvalid_ShouldThrowBadRequestAndSendNothing(string? accountId) =>
        _fixture.ShouldRejectAsync(
            () => _operations.CreateIndividualChatAsync(
                OperationsFixture.AccountId,
                new CreateIndividualChatRequest { AccountId = accountId },
                CancellationToken.None),
            nameof(CreateIndividualChatRequest.AccountId));
}

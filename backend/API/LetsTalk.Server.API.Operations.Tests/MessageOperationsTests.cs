using FluentAssertions;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Core.Features.Message.Queries.GetMessages;
using LetsTalk.Server.API.Models.Message;
using LetsTalk.Server.Models.Dtos;
using MediatR;

namespace LetsTalk.Server.API.Operations.Tests;

[TestFixture]
public class MessageOperationsTests
{
    private const string MessageId = "message-1";
    private const string Text = "hello";

    private OperationsFixture _fixture = null!;
    private MessageOperations _operations = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new OperationsFixture();
        _operations = new MessageOperations(
            _fixture.Mediator.Object,
            _fixture.Mapper,
            _fixture.SignPackageService,
            _fixture.MessagingSettings);
    }

    [TestCase(0)]
    [TestCase(3)]
    public async Task GetMessagesAsync_WhenCalled_ShouldSendGetMessagesQueryWithTheConfiguredPageSize(int page)
    {
        // Arrange
        List<MessageDto> messages = [new() { Id = MessageId }];
        _fixture.Returns(messages);

        // Act
        var result = await _operations.GetMessagesAsync(
            OperationsFixture.AccountId, OperationsFixture.ChatId, page, CancellationToken.None);

        // Assert
        result.Should().BeSameAs(messages);
        _fixture.ShouldHaveSent(new GetMessagesQuery(
            OperationsFixture.AccountId, OperationsFixture.ChatId, page, OperationsFixture.MessagesPerPage));
    }

    [Test]
    public async Task SendMessageAsync_WhenValid_ShouldSendTheCommandWithTheAccountAsSender()
    {
        // Arrange
        var message = new MessageDto { Id = MessageId };
        _fixture.Returns(new CreateMessageResponse { Dto = message });

        // Act
        var result = await _operations.SendMessageAsync(
            OperationsFixture.AccountId,
            new CreateMessageRequest
            {
                ChatId = OperationsFixture.ChatId,
                Text = Text,
                Image = OperationsFixture.Image(OperationsFixture.ValidSignature)
            },
            CancellationToken.None);

        // Assert
        result.Should().BeSameAs(message);
        _fixture.ShouldHaveSent(new CreateMessageCommand
        {
            SenderId = OperationsFixture.AccountId,
            ChatId = OperationsFixture.ChatId,
            Text = Text,
            Image = OperationsFixture.Image(OperationsFixture.ValidSignature)
        });
    }

    [TestCase(null, Text, null, "ChatId")]
    [TestCase("0", Text, null, "ChatId")]
    [TestCase(OperationsFixture.ChatId, " ", null, "")]
    [TestCase(OperationsFixture.ChatId, Text, "forged", "Image")]
    public Task SendMessageAsync_WhenTheRequestIsInvalid_ShouldThrowBadRequestAndSendNothing(
        string? chatId, string? text, string? signature, string field) =>
        _fixture.ShouldRejectAsync(
            () => _operations.SendMessageAsync(
                OperationsFixture.AccountId,
                new CreateMessageRequest
                {
                    ChatId = chatId,
                    Text = text,
                    Image = signature == null ? null : OperationsFixture.Image(signature)
                },
                CancellationToken.None),
            field);

    [Test]
    public async Task MarkAsReadAsync_WhenCalled_ShouldSendReadMessageCommandOfTheAccount()
    {
        // Arrange
        _fixture.Returns(Unit.Value);

        // Act
        await _operations.MarkAsReadAsync(
            OperationsFixture.AccountId, OperationsFixture.ChatId, MessageId, CancellationToken.None);

        // Assert
        _fixture.ShouldHaveSent(new ReadMessageCommand
        {
            ChatId = OperationsFixture.ChatId,
            AccountId = OperationsFixture.AccountId,
            MessageId = MessageId
        });
    }
}

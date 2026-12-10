using AutoMapper;
using FluentAssertions;
using LetsTalk.Server.API.Controllers;
using LetsTalk.Server.API.Models.Chat;
using LetsTalk.Server.API.Models.Message;
using LetsTalk.Server.API.Models.Profile;
using LetsTalk.Server.API.Models.VideoCall;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.Models.Dtos;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace LetsTalk.Server.API.Tests;

/// <summary>
/// Each REST action that GraphQL mirrors calls the shared operation with the signed-in account and answers with its
/// result, so REST and GraphQL run the same code (spec 007, FR-017).
/// </summary>
[TestFixture]
public class MirroredActionTests
{
    private const string AccountId = "account-1";
    private const string ChatId = "chat-1";
    private const string MessageId = "message-1";

    private readonly CancellationToken _cancellationToken = new CancellationTokenSource().Token;

    [Test]
    public async Task AccountGet_WhenCalled_ShouldReturnTheAccountsOfTheOperation()
    {
        List<AccountDto> accounts = [new() { Id = "2" }];
        var operations = new Mock<IAccountOperations>();
        operations.Setup(x => x.GetAccountsAsync(AccountId, _cancellationToken)).ReturnsAsync(accounts);

        var result = await SignedIn(new AccountController(operations.Object)).GetAsync(_cancellationToken);

        OkValue(result.Result).Should().BeSameAs(accounts);
    }

    [Test]
    public async Task ChatGet_WhenCalled_ShouldReturnTheChatsOfTheOperation()
    {
        List<ChatDto> chats = [new() { Id = ChatId }];
        var operations = new Mock<IChatOperations>();
        operations.Setup(x => x.GetChatsAsync(AccountId, _cancellationToken)).ReturnsAsync(chats);

        var result = await SignedIn(new ChatController(operations.Object)).GetAsync(_cancellationToken);

        OkValue(result.Result).Should().BeSameAs(chats);
    }

    [Test]
    public async Task ChatPost_WhenCalled_ShouldReturnTheChatOfTheOperation()
    {
        var request = new CreateIndividualChatRequest { AccountId = "2" };
        var chat = new ChatDtoBase { Id = ChatId };
        var operations = new Mock<IChatOperations>();
        operations.Setup(x => x.CreateIndividualChatAsync(AccountId, request, _cancellationToken)).ReturnsAsync(chat);

        var result = await SignedIn(new ChatController(operations.Object)).PostAsync(request, _cancellationToken);

        OkValue(result.Result).Should().BeSameAs(chat);
    }

    [Test]
    public async Task MessageGet_WhenCalled_ShouldReturnThePageOfTheOperation()
    {
        List<MessageDto> messages = [new() { Id = MessageId }];
        var operations = new Mock<IMessageOperations>();
        operations.Setup(x => x.GetMessagesAsync(AccountId, ChatId, 3, _cancellationToken)).ReturnsAsync(messages);

        var result = await SignedIn(MessageController(operations)).GetAsync(ChatId, 3, _cancellationToken);

        OkValue(result.Result).Should().BeSameAs(messages);
    }

    [Test]
    public async Task MessagePost_WhenCalled_ShouldReturnTheMessageOfTheOperation()
    {
        var request = new CreateMessageRequest { ChatId = ChatId, Text = "hello" };
        var message = new MessageDto { Id = MessageId };
        var operations = new Mock<IMessageOperations>();
        operations.Setup(x => x.SendMessageAsync(AccountId, request, _cancellationToken)).ReturnsAsync(message);

        var result = await SignedIn(MessageController(operations)).PostAsync(request, _cancellationToken);

        OkValue(result.Result).Should().BeSameAs(message);
    }

    [Test]
    public async Task MessageMarkAsRead_WhenCalled_ShouldCallTheOperation()
    {
        var operations = new Mock<IMessageOperations>();

        var result = await SignedIn(MessageController(operations)).MarkAsReadAsync(ChatId, MessageId, _cancellationToken);

        result.Should().BeOfType<OkResult>();
        operations.Verify(x => x.MarkAsReadAsync(AccountId, ChatId, MessageId, _cancellationToken), Times.Once);
    }

    [Test]
    public async Task ProfileGet_WhenCalled_ShouldReturnTheProfileOfTheOperation()
    {
        var profile = new ProfileDto { Id = AccountId };
        var operations = new Mock<IProfileOperations>();
        operations.Setup(x => x.GetProfileAsync(AccountId, _cancellationToken)).ReturnsAsync(profile);

        var result = await SignedIn(new ProfileController(operations.Object)).GetProfileAsync(_cancellationToken);

        OkValue(result.Result).Should().BeSameAs(profile);
    }

    [Test]
    public async Task ProfilePut_WhenCalled_ShouldReturnTheProfileOfTheOperation()
    {
        var request = new UpdateProfileRequest { FirstName = "Ann", LastName = "Lee" };
        var profile = new ProfileDto { FirstName = "Ann" };
        var operations = new Mock<IProfileOperations>();
        operations.Setup(x => x.UpdateProfileAsync(AccountId, request, _cancellationToken)).ReturnsAsync(profile);

        var result = await SignedIn(new ProfileController(operations.Object)).PutAsync(request, _cancellationToken);

        OkValue(result.Result).Should().BeSameAs(profile);
    }

    [Test]
    public async Task CallSettings_WhenCalled_ShouldReturnTheSettingsOfTheOperation()
    {
        var settings = new CallSettingsDto { IceServerConfiguration = "ice" };
        var operations = new Mock<ICallOperations>();
        operations.Setup(x => x.GetCallSettingsAsync(_cancellationToken)).ReturnsAsync(settings);

        var result = await SignedIn(new CallController(operations.Object)).GetCallSettingsAsync(_cancellationToken);

        OkValue(result.Result).Should().BeSameAs(settings);
    }

    [Test]
    public async Task StartOutgoingCall_WhenCalled_ShouldReturnTheCallOfTheOperation()
    {
        var request = new StartOutgoingCallRequest { ChatId = ChatId, Offer = "offer" };
        var started = new StartOutgoingCallDto { CallId = "call-1" };
        var operations = new Mock<ICallOperations>();
        operations.Setup(x => x.StartOutgoingCallAsync(AccountId, request, _cancellationToken)).ReturnsAsync(started);

        var result = await SignedIn(new CallController(operations.Object)).StartOutgoingCallAsync(request, _cancellationToken);

        OkValue(result.Result).Should().BeSameAs(started);
    }

    [Test]
    public async Task HandleIncomingCall_WhenCalled_ShouldCallTheOperation()
    {
        var request = new HandleIncomingCallRequest { CallId = "call-1", ChatId = ChatId, Answer = "answer" };
        var operations = new Mock<ICallOperations>();

        var result = await SignedIn(new CallController(operations.Object)).HandleIncomingCallAsync(request, _cancellationToken);

        result.Should().BeOfType<OkResult>();
        operations.Verify(x => x.HandleIncomingCallAsync(AccountId, request, _cancellationToken), Times.Once);
    }

    [Test]
    public async Task LogConnectionEstablished_WhenCalled_ShouldCallTheOperation()
    {
        var request = new LogConnectionEstablishedRequest { CallId = "call-1", ChatId = ChatId };
        var operations = new Mock<ICallOperations>();

        var result = await SignedIn(new CallController(operations.Object))
            .LogConnectionEstablishedAsync(request, _cancellationToken);

        result.Should().BeOfType<OkResult>();
        operations.Verify(x => x.LogConnectionEstablishedAsync(AccountId, request, _cancellationToken), Times.Once);
    }

    [Test]
    public async Task LogRtcError_WhenCalled_ShouldCallTheOperation()
    {
        var request = new LogRtcErrorRequest { CallId = "call-1", ChatId = ChatId, Error = "error" };
        var operations = new Mock<ICallOperations>();

        var result = await SignedIn(new CallController(operations.Object)).LogRtcErrorAsync(request, _cancellationToken);

        result.Should().BeOfType<OkResult>();
        operations.Verify(x => x.LogRtcErrorAsync(AccountId, request, _cancellationToken), Times.Once);
    }

    // The preview callbacks have no GraphQL mirror and keep sending their commands themselves
    private static MessageController MessageController(Mock<IMessageOperations> operations) =>
        new(operations.Object, Mock.Of<IMediator>(), Mock.Of<IMapper>());

    private static T SignedIn<T>(T controller)
        where T : ControllerBase
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Items["AccountId"] = AccountId;
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        return controller;
    }

    private static object? OkValue(IActionResult? result) => result.Should().BeOfType<OkObjectResult>().Which.Value;
}

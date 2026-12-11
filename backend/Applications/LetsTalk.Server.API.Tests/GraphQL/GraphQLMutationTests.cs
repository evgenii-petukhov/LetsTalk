using FluentAssertions;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Models.Chat;
using LetsTalk.Server.API.Models.Message;
using LetsTalk.Server.Models.Dtos;
using LetsTalk.Server.Telemetry.Models;
using MediatR;
using Moq;

namespace LetsTalk.Server.API.Tests.GraphQL;

[TestFixture]
public class GraphQLMutationTests
{
    private const string ChatId = "chat-1";
    private const string CallId = "call-1";
    private const string MessageId = "message-1";
    private const string Text = "hello";
    private const string FirstName = "Ann";
    private const string LastName = "Lee";

    private const string CreateIndividualChat =
        "mutation($input: CreateIndividualChatInput!) { createIndividualChat(input: $input) { id } }";
    private const string SendMessage =
        "mutation($input: SendMessageInput!) { sendMessage(input: $input) { id } }";
    private const string UpdateProfile =
        "mutation($input: UpdateProfileInput!) { updateProfile(input: $input) { firstName } }";

    private readonly List<object> _sent = [];
    private GraphQLTestHost _host = null!;

    [SetUp]
    public async Task SetUp()
    {
        _sent.Clear();
        _host = await GraphQLTestHost.StartAsync();
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task CreateIndividualChat_WhenValid_ShouldSendTheCommandOfTheController()
    {
        // Arrange
        Returns(new CreateIndividualChatResponse { Dto = new() { Id = ChatId } });

        // Act
        var response = await _host.ExecuteAsync(CreateIndividualChat, new { input = new { accountId = "2" } });

        // Assert
        response.HasErrors.Should().BeFalse(response.Body);
        response.Data.GetProperty("createIndividualChat").GetProperty("id").GetString().Should().Be(ChatId);
        VerifySent(new CreateIndividualChatCommand(GraphQLTestHost.AccountId, "2"));
    }

    [Test]
    public async Task SendMessage_WhenValid_ShouldSendTheCommandOfTheControllerWithTheCallerAsSender()
    {
        // Arrange
        Returns(new CreateMessageResponse { Dto = new() { Id = MessageId } });

        // Act
        var response = await _host.ExecuteAsync(SendMessage, new
        {
            input = new { chatId = ChatId, text = Text, image = Image(GraphQLTestHost.ValidSignature) }
        });

        // Assert
        response.HasErrors.Should().BeFalse(response.Body);
        response.Data.GetProperty("sendMessage").GetProperty("id").GetString().Should().Be(MessageId);
        VerifySent(new CreateMessageCommand
        {
            SenderId = GraphQLTestHost.AccountId,
            ChatId = ChatId,
            Text = Text,
            Image = new ImageRequestModel
            {
                Id = "image-1",
                Width = 10,
                Height = 20,
                ImageFormat = 1,
                FileStorageTypeId = 2,
                Signature = GraphQLTestHost.ValidSignature
            }
        });
    }

    [Test]
    public async Task MarkAsRead_WhenCalled_ShouldSendTheCommandOfTheController()
    {
        // Arrange
        Returns(Unit.Value);

        // Act
        var response = await _host.ExecuteAsync(
            "mutation($chatId: String!, $messageId: String!) { markAsRead(chatId: $chatId, messageId: $messageId) }",
            new { chatId = ChatId, messageId = MessageId });

        // Assert
        ShouldBeTrue(response, "markAsRead");
        VerifySent(new ReadMessageCommand
        {
            ChatId = ChatId,
            AccountId = GraphQLTestHost.AccountId,
            MessageId = MessageId
        });
    }

    [Test]
    public async Task UpdateProfile_WhenValid_ShouldSendTheCommandOfTheControllerForTheCaller()
    {
        // Arrange
        Returns(new ProfileDto { FirstName = FirstName });

        // Act
        var response = await _host.ExecuteAsync(
            UpdateProfile, new { input = new { firstName = FirstName, lastName = LastName } });

        // Assert
        response.HasErrors.Should().BeFalse(response.Body);
        response.Data.GetProperty("updateProfile").GetProperty("firstName").GetString().Should().Be(FirstName);
        VerifySent(new UpdateProfileCommand
        {
            AccountId = GraphQLTestHost.AccountId,
            FirstName = FirstName,
            LastName = LastName
        });
    }

    [Test]
    public async Task StartOutgoingCall_WhenCalled_ShouldSendTheCommandOfTheController()
    {
        // Arrange
        Returns(new StartOutgoingCallDto { CallId = CallId });

        // Act
        var response = await _host.ExecuteAsync(
            "mutation($input: StartOutgoingCallInput!) { startOutgoingCall(input: $input) { callId } }",
            new
            {
                input = new
                {
                    chatId = ChatId,
                    offer = "offer",
                    iceGatheringElapsedMs = 15,
                    iceGatheringCollectedAll = true,
                    connectionDiagnostics = Diagnostics()
                }
            });

        // Assert
        response.HasErrors.Should().BeFalse(response.Body);
        response.Data.GetProperty("startOutgoingCall").GetProperty("callId").GetString().Should().Be(CallId);
        VerifySent(new StartOutgoingCallCommand(
            GraphQLTestHost.AccountId, ChatId, "offer", 15, true, ExpectedDiagnostics()));
    }

    [Test]
    public async Task HandleIncomingCall_WhenCalled_ShouldSendTheCommandOfTheController()
    {
        // Arrange
        Returns(Unit.Value);

        // Act
        var response = await _host.ExecuteAsync(
            "mutation($input: HandleIncomingCallInput!) { handleIncomingCall(input: $input) }",
            new
            {
                input = new
                {
                    callId = CallId,
                    chatId = ChatId,
                    answer = "answer",
                    iceGatheringElapsedMs = 15,
                    iceGatheringCollectedAll = false,
                    connectionDiagnostics = Diagnostics()
                }
            });

        // Assert
        ShouldBeTrue(response, "handleIncomingCall");
        VerifySent(new HandleIncomingCallCommand(
            CallId, GraphQLTestHost.AccountId, ChatId, "answer", 15, false, ExpectedDiagnostics()));
    }

    [Test]
    public async Task LogConnectionEstablished_WhenCalled_ShouldSendTheCommandOfTheController()
    {
        // Arrange
        Returns(Unit.Value);

        // Act
        var response = await _host.ExecuteAsync(
            "mutation($input: LogConnectionEstablishedInput!) { logConnectionEstablished(input: $input) }",
            new { input = new { callId = CallId, chatId = ChatId, connectionDiagnostics = Diagnostics() } });

        // Assert
        ShouldBeTrue(response, "logConnectionEstablished");
        VerifySent(new LogConnectionEstablishedCommand(
            CallId, GraphQLTestHost.AccountId, ChatId, ExpectedDiagnostics()));
    }

    [Test]
    public async Task LogRtcError_WhenCalled_ShouldSendTheCommandOfTheController()
    {
        // Arrange
        Returns(Unit.Value);

        // Act
        var response = await _host.ExecuteAsync(
            "mutation($input: LogRtcErrorInput!) { logRtcError(input: $input) }",
            new
            {
                input = new
                {
                    callId = CallId,
                    chatId = ChatId,
                    connectionDiagnostics = Diagnostics(),
                    // The same value the web app sends over REST
                    errorType = nameof(RtcErrorType.IceServer),
                    error = "error",
                    errorMessage = "message",
                    stackTrace = "trace"
                }
            });

        // Assert
        ShouldBeTrue(response, "logRtcError");
        VerifySent(new LogRtcErrorCommand(
            CallId, GraphQLTestHost.AccountId, ChatId, ExpectedDiagnostics(), RtcErrorType.IceServer,
            "error", "message", "trace"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("0")]
    public async Task CreateIndividualChat_WhenTheAccountIsInvalid_ShouldAnswerBadRequest(string? accountId)
    {
        var response = await _host.ExecuteAsync(CreateIndividualChat, new { input = new { accountId } });

        ShouldBeRejected(response, "AccountId");
    }

    [TestCase(null, Text, null, "ChatId")]
    [TestCase("0", Text, null, "ChatId")]
    [TestCase(ChatId, " ", null, "")]
    [TestCase(ChatId, Text, "forged", "Image")]
    public async Task SendMessage_WhenTheRequestIsInvalid_ShouldAnswerBadRequest(
        string? chatId, string? text, string? signature, string field)
    {
        var image = signature == null ? null : Image(signature);

        var response = await _host.ExecuteAsync(SendMessage, new { input = new { chatId, text, image } });

        ShouldBeRejected(response, field);
    }

    [TestCase(null, LastName, null, "FirstName")]
    [TestCase(FirstName, "", null, "LastName")]
    [TestCase(FirstName, LastName, "forged", "Image")]
    public async Task UpdateProfile_WhenTheRequestIsInvalid_ShouldAnswerBadRequest(
        string? firstName, string? lastName, string? signature, string field)
    {
        var image = signature == null ? null : Image(signature);

        var response = await _host.ExecuteAsync(UpdateProfile, new { input = new { firstName, lastName, image } });

        ShouldBeRejected(response, field);
    }

    [Test]
    public async Task Mutation_WhenNotSignedIn_ShouldSendNothing()
    {
        var response = await _host.ExecuteAsync(
            $"mutation {{ markAsRead(chatId: \"{ChatId}\", messageId: \"{MessageId}\") }}", _ => { });

        response.ErrorCode.Should().Be("UNAUTHENTICATED");
        _host.Mediator.Invocations.Should().BeEmpty();
    }

    private static object Image(string signature) => new
    {
        id = "image-1",
        width = 10,
        height = 20,
        imageFormat = 1,
        fileStorageTypeId = 2,
        signature
    };

    private static object Diagnostics() => new { connectionState = "connected", browser = "Firefox" };

    private static ConnectionDiagnostics ExpectedDiagnostics() => new()
    {
        ConnectionState = "connected",
        Browser = "Firefox"
    };

    private static void ShouldBeTrue(GraphQLResponse response, string field)
    {
        response.HasErrors.Should().BeFalse(response.Body);
        response.Data.GetProperty(field).GetBoolean().Should().BeTrue();
    }

    private void ShouldBeRejected(GraphQLResponse response, string field)
    {
        response.HasErrors.Should().BeTrue(response.Body);
        response.ErrorCode.Should().Be("BAD_REQUEST", response.Body);
        response.FirstError.GetProperty("extensions").GetProperty("validationErrors")
            .TryGetProperty(field, out _).Should().BeTrue(response.Body);
        _host.Mediator.Invocations.Should().BeEmpty();
    }

    private void Returns<TResponse>(TResponse response) =>
        _host.Mediator
            .Setup(x => x.Send(It.IsAny<IRequest<TResponse>>(), It.IsAny<CancellationToken>()))
            .Callback((IRequest<TResponse> request, CancellationToken _) => _sent.Add(request))
            .ReturnsAsync(response);

    private void VerifySent<TCommand>(TCommand expected)
        where TCommand : class =>
        _sent.Should().ContainSingle()
            .Which.Should().BeOfType<TCommand>()
            .Which.Should().BeEquivalentTo(expected);
}

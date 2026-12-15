using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Core.Features.VideoCall.Commands.LogRtcError;
using LetsTalk.Server.API.Middleware.Exceptions;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using LetsTalk.Server.Telemetry.Abstractions;
using LetsTalk.Server.Telemetry.Models;
using Moq;

namespace LetsTalk.Server.API.Core.Tests.Handlers;

[TestFixture]
public class LogRtcErrorCommandHandlerTests
{
    private const string CallId = "call-id";
    private const string AccountId = "account-id";
    private const string ChatId = "chat-id";

    private static readonly ConnectionDiagnostics Diagnostics = new();

    private Mock<IChatAgnosticService> _chatAgnosticServiceMock;
    private Mock<ITelemetryService> _telemetryServiceMock;
    private LogRtcErrorCommandHandler _handler;

    [SetUp]
    public void SetUp()
    {
        _chatAgnosticServiceMock = new Mock<IChatAgnosticService>();
        _telemetryServiceMock = new Mock<ITelemetryService>();
        _handler = new LogRtcErrorCommandHandler(
            _chatAgnosticServiceMock.Object,
            _telemetryServiceMock.Object);
    }

    [Test]
    public async Task Handle_WhenCallerIsChatMember_ShouldTrack()
    {
        // Arrange
        _chatAgnosticServiceMock
            .Setup(x => x.IsAccountChatMemberAsync(ChatId, AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        await _handler.Handle(CreateCommand(), CancellationToken.None);

        // Assert
        _telemetryServiceMock.Verify(
            x => x.TrackConnectionFailed(
                CallId, ChatId, AccountId, Diagnostics, RtcErrorType.Media, "error", "message", "trace"),
            Times.Once);
    }

    [Test]
    public void Handle_WhenCallerIsNotChatMember_ShouldRefuseAndTrackNothing()
    {
        // Act & Assert
        Assert.ThrowsAsync<NotFoundException>(() => _handler.Handle(CreateCommand(), CancellationToken.None));

        _telemetryServiceMock.VerifyNoOtherCalls();
    }

    private static LogRtcErrorCommand CreateCommand() =>
        new(CallId, AccountId, ChatId, Diagnostics, RtcErrorType.Media, "error", "message", "trace");
}

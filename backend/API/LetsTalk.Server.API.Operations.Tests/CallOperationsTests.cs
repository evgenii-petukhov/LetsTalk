using FluentAssertions;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Core.Features.VideoCall.Queries.GetCallSettings;
using LetsTalk.Server.API.Models.VideoCall;
using LetsTalk.Server.Models.Dtos;
using LetsTalk.Server.Telemetry.Models;
using MediatR;

namespace LetsTalk.Server.API.Operations.Tests;

[TestFixture]
public class CallOperationsTests
{
    private const string Offer = "offer";
    private const string Answer = "answer";
    private const int ElapsedMs = 15;

    private OperationsFixture _fixture = null!;
    private CallOperations _operations = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new OperationsFixture();
        _operations = new CallOperations(_fixture.Mediator.Object);
    }

    [Test]
    public async Task GetCallSettingsAsync_WhenCalled_ShouldSendGetCallSettingsQuery()
    {
        // Arrange
        var settings = new CallSettingsDto { IceServerConfiguration = "ice" };
        _fixture.Returns(settings);

        // Act
        var result = await _operations.GetCallSettingsAsync(CancellationToken.None);

        // Assert
        result.Should().BeSameAs(settings);
        // The query has no properties: its type is all there is to check
        _fixture.Sent.Should().ContainSingle().Which.Should().BeOfType<GetCallSettingsQuery>();
    }

    [Test]
    public async Task StartOutgoingCallAsync_WhenCalled_ShouldSendTheCommandOfTheAccount()
    {
        // Arrange
        var started = new StartOutgoingCallDto { CallId = OperationsFixture.CallId };
        _fixture.Returns(started);

        // Act
        var result = await _operations.StartOutgoingCallAsync(
            OperationsFixture.AccountId,
            new StartOutgoingCallRequest
            {
                ChatId = OperationsFixture.ChatId,
                Offer = Offer,
                IceGatheringElapsedMs = ElapsedMs,
                IceGatheringCollectedAll = true,
                ConnectionDiagnostics = OperationsFixture.Diagnostics()
            },
            CancellationToken.None);

        // Assert
        result.Should().BeSameAs(started);
        _fixture.ShouldHaveSent(new StartOutgoingCallCommand(
            OperationsFixture.AccountId, OperationsFixture.ChatId, Offer, ElapsedMs, true, OperationsFixture.Diagnostics()));
    }

    [Test]
    public async Task HandleIncomingCallAsync_WhenCalled_ShouldSendTheCommandOfTheAccount()
    {
        // Arrange
        _fixture.Returns(Unit.Value);

        // Act
        await _operations.HandleIncomingCallAsync(
            OperationsFixture.AccountId,
            new HandleIncomingCallRequest
            {
                CallId = OperationsFixture.CallId,
                ChatId = OperationsFixture.ChatId,
                Answer = Answer,
                IceGatheringElapsedMs = ElapsedMs,
                IceGatheringCollectedAll = false,
                ConnectionDiagnostics = OperationsFixture.Diagnostics()
            },
            CancellationToken.None);

        // Assert
        _fixture.ShouldHaveSent(new HandleIncomingCallCommand(
            OperationsFixture.CallId, OperationsFixture.AccountId, OperationsFixture.ChatId, Answer, ElapsedMs, false,
            OperationsFixture.Diagnostics()));
    }

    [Test]
    public async Task LogConnectionEstablishedAsync_WhenCalled_ShouldSendTheCommandOfTheAccount()
    {
        // Arrange
        _fixture.Returns(Unit.Value);

        // Act
        await _operations.LogConnectionEstablishedAsync(
            OperationsFixture.AccountId,
            new LogConnectionEstablishedRequest
            {
                CallId = OperationsFixture.CallId,
                ChatId = OperationsFixture.ChatId,
                ConnectionDiagnostics = OperationsFixture.Diagnostics()
            },
            CancellationToken.None);

        // Assert
        _fixture.ShouldHaveSent(new LogConnectionEstablishedCommand(
            OperationsFixture.CallId, OperationsFixture.AccountId, OperationsFixture.ChatId, OperationsFixture.Diagnostics()));
    }

    [Test]
    public async Task LogRtcErrorAsync_WhenCalled_ShouldSendTheCommandOfTheAccount()
    {
        // Arrange
        _fixture.Returns(Unit.Value);

        // Act
        await _operations.LogRtcErrorAsync(
            OperationsFixture.AccountId,
            new LogRtcErrorRequest
            {
                CallId = OperationsFixture.CallId,
                ChatId = OperationsFixture.ChatId,
                ConnectionDiagnostics = OperationsFixture.Diagnostics(),
                ErrorType = RtcErrorType.IceServer,
                Error = "error",
                ErrorMessage = "message",
                StackTrace = "trace"
            },
            CancellationToken.None);

        // Assert
        _fixture.ShouldHaveSent(new LogRtcErrorCommand(
            OperationsFixture.CallId, OperationsFixture.AccountId, OperationsFixture.ChatId, OperationsFixture.Diagnostics(),
            RtcErrorType.IceServer, "error", "message", "trace"));
    }
}

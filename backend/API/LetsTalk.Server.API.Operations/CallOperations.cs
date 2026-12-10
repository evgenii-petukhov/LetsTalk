using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Core.Features.VideoCall.Queries.GetCallSettings;
using LetsTalk.Server.API.Models.VideoCall;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.Models.Dtos;
using MediatR;

namespace LetsTalk.Server.API.Operations;

public sealed class CallOperations(IMediator mediator) : ICallOperations
{
    public Task<CallSettingsDto> GetCallSettingsAsync(CancellationToken cancellationToken) =>
        mediator.Send(new GetCallSettingsQuery(), cancellationToken);

    public Task<StartOutgoingCallDto> StartOutgoingCallAsync(
        string accountId,
        StartOutgoingCallRequest request,
        CancellationToken cancellationToken) =>
        mediator.Send(
            new StartOutgoingCallCommand(
                accountId,
                request.ChatId!,
                request.Offer!,
                request.IceGatheringElapsedMs,
                request.IceGatheringCollectedAll,
                request.ConnectionDiagnostics!),
            cancellationToken);

    public Task HandleIncomingCallAsync(
        string accountId,
        HandleIncomingCallRequest request,
        CancellationToken cancellationToken) =>
        mediator.Send(
            new HandleIncomingCallCommand(
                request.CallId!,
                accountId,
                request.ChatId!,
                request.Answer!,
                request.IceGatheringElapsedMs,
                request.IceGatheringCollectedAll,
                request.ConnectionDiagnostics!),
            cancellationToken);

    public Task LogConnectionEstablishedAsync(
        string accountId,
        LogConnectionEstablishedRequest request,
        CancellationToken cancellationToken) =>
        mediator.Send(
            new LogConnectionEstablishedCommand(
                request.CallId!,
                accountId,
                request.ChatId!,
                request.ConnectionDiagnostics!),
            cancellationToken);

    public Task LogRtcErrorAsync(
        string accountId,
        LogRtcErrorRequest request,
        CancellationToken cancellationToken) =>
        mediator.Send(
            new LogRtcErrorCommand(
                request.CallId!,
                accountId,
                request.ChatId!,
                request.ConnectionDiagnostics!,
                request.ErrorType,
                request.Error!,
                request.ErrorMessage!,
                request.StackTrace!),
            cancellationToken);
}

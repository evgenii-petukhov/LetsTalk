using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Middleware.Exceptions;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using LetsTalk.Server.Telemetry.Abstractions;
using MediatR;

namespace LetsTalk.Server.API.Core.Features.VideoCall.Commands.LogRtcError;

public class LogRtcErrorCommandHandler(
    IChatAgnosticService chatAgnosticService,
    ITelemetryService telemetryService) : IRequestHandler<LogRtcErrorCommand, Unit>
{
    private readonly IChatAgnosticService _chatAgnosticService = chatAgnosticService;
    private readonly ITelemetryService _telemetryService = telemetryService;

    public async Task<Unit> Handle(LogRtcErrorCommand request, CancellationToken cancellationToken)
    {
        if (!await _chatAgnosticService.IsAccountChatMemberAsync(request.ChatId, request.AccountId, cancellationToken))
        {
            throw new NotFoundException($"Chat with id '{request.ChatId}' was not found.");
        }

        _telemetryService.TrackConnectionFailed(
            request.CallId,
            request.ChatId,
            request.AccountId,
            request.ConnectionDiagnostics,
            request.ErrorType,
            request.Error,
            request.ErrorMessage,
            request.StackTrace);

        return Unit.Value;
    }
}

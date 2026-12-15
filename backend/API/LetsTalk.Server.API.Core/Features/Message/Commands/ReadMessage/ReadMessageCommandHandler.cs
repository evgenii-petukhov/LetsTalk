using LetsTalk.Server.API.Core.Abstractions;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Middleware.Exceptions;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using MediatR;

namespace LetsTalk.Server.API.Core.Features.Message.Commands.ReadMessage;

public class ReadMessageCommandHandler(
    IMessageAgnosticService messageAgnosticService,
    IChatAgnosticService chatAgnosticService,
    IChatCacheManager chatCacheManager) : IRequestHandler<ReadMessageCommand, Unit>
{
    private readonly IMessageAgnosticService _messageAgnosticService = messageAgnosticService;
    private readonly IChatAgnosticService _chatAgnosticService = chatAgnosticService;
    private readonly IChatCacheManager _chatCacheManager = chatCacheManager;

    public async Task<Unit> Handle(ReadMessageCommand request, CancellationToken cancellationToken)
    {
        // The request names a chat and a message: the caller must belong to the one, and the other must be in it
        // (spec 008, FR-001 to FR-003)
        if (!await _chatAgnosticService.IsAccountChatMemberAsync(request.ChatId!, request.AccountId!, cancellationToken)
            || await _messageAgnosticService.GetSenderIdAsync(request.MessageId!, request.ChatId!, cancellationToken) is null)
        {
            throw new NotFoundException($"Chat with id '{request.ChatId}' was not found.");
        }

        await _messageAgnosticService.MarkAsReadAsync(
            request.ChatId!,
            request.AccountId!,
            request.MessageId!,
            cancellationToken);

        await _chatCacheManager.ClearAsync(request.AccountId!);

        return Unit.Value;
    }
}

using AutoMapper;
using LetsTalk.Server.API.Core.Abstractions;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Middleware.Exceptions;
using LetsTalk.Server.Models.Dtos;
using LetsTalk.Server.Models.Kafka;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using MediatR;

namespace LetsTalk.Server.API.Core.Features.Message.Commands.SetImagePreview;

public class SetImagePreviewCommandHandler(
    IMessageAgnosticService messageAgnosticService,
    IChatAgnosticService chatAgnosticService,
    IProducer<Notification> producer,
    IMapper mapper,
    IMessageCacheManager messageCacheManager) : IRequestHandler<SetImagePreviewCommand, Unit>
{
    private readonly IMessageAgnosticService _messageAgnosticService = messageAgnosticService;
    private readonly IChatAgnosticService _chatAgnosticService = chatAgnosticService;
    private readonly IMapper _mapper = mapper;
    private readonly IProducer<Notification> _producer = producer;
    private readonly IMessageCacheManager _messageCacheManager = messageCacheManager;

    public async Task<Unit> Handle(SetImagePreviewCommand request, CancellationToken cancellationToken)
    {
        // Only the user who posted the message can get a preview added to it (spec 008, FR-005)
        var senderId = await _messageAgnosticService.GetSenderIdAsync(request.MessageId!, request.ChatId!, cancellationToken);
        if (senderId is null || senderId != request.AccountId)
        {
            throw new NotFoundException($"Message with id '{request.MessageId}' was not found.");
        }

        var message = await _messageAgnosticService.SaveImagePreviewAsync(
            request.MessageId!,
            request.ChatId!,
            request.Filename!,
            request.ImageFormat,
            request.Width,
            request.Height,
            request.FileStorageTypeId,
            cancellationToken: cancellationToken);

        var accountIds = await _chatAgnosticService.GetChatMemberAccountIdsAsync(request.ChatId!, cancellationToken);
        var imagePreviewDto = _mapper.Map<ImagePreviewDto>(message);

        await Task.WhenAll([
            Task.WhenAll(accountIds.Select(accountId => _producer.PublishAsync(
                new Notification
                {
                    RecipientId = accountId,
                    ImagePreview = imagePreviewDto
                }, cancellationToken))),
            _messageCacheManager.ClearAsync(message.ChatId!)
        ]);

        return Unit.Value;
    }
}

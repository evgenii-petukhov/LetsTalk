using AutoMapper;
using LetsTalk.Server.API.Core.Abstractions;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Middleware.Exceptions;
using LetsTalk.Server.Models.Dtos;
using LetsTalk.Server.Models.Kafka;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using LetsTalk.Server.Persistence.AgnosticServices.Models;
using MediatR;

namespace LetsTalk.Server.API.Core.Features.Message.Commands.SetImagePreview;

/// <summary>
/// A message keeps the first picture preview saved for it, because a resize job can run more than once (spec 012, FR-010).
/// - A later report with another file queues the removal of that file (nothing else would refer to it, FR-011).
/// - A later report still notifies and clears the cache (the first one may have stopped before it did, FR-012).
/// </summary>
public class SetImagePreviewCommandHandler(
    IMessageAgnosticService messageAgnosticService,
    IChatAgnosticService chatAgnosticService,
    IProducer<Notification> producer,
    IMapper mapper,
    IMessageCacheManager messageCacheManager,
    IProducer<RemoveImageRequest> removeImageProducer) : IRequestHandler<SetImagePreviewCommand, Unit>
{
    private readonly IMessageAgnosticService _messageAgnosticService = messageAgnosticService;
    private readonly IChatAgnosticService _chatAgnosticService = chatAgnosticService;
    private readonly IMapper _mapper = mapper;
    private readonly IProducer<Notification> _producer = producer;
    private readonly IMessageCacheManager _messageCacheManager = messageCacheManager;
    private readonly IProducer<RemoveImageRequest> _removeImageProducer = removeImageProducer;

    public async Task<Unit> Handle(SetImagePreviewCommand request, CancellationToken cancellationToken)
    {
        // Only the user who posted the message can get a preview added to it (spec 008, FR-005)
        var senderId = await _messageAgnosticService.GetSenderIdAsync(request.MessageId!, request.ChatId!, cancellationToken);
        if (senderId is null || senderId != request.AccountId)
        {
            throw new NotFoundException($"Message with id '{request.MessageId}' was not found.");
        }

        var existing = await _messageAgnosticService.GetImagePreviewAsync(request.MessageId!, request.ChatId!, cancellationToken);
        MessageServiceModel? saved = null;
        if (existing is null)
        {
            saved = await SaveAsync(request, cancellationToken);
        }
        else
        {
            await RemoveExtraFileAsync(request, existing, cancellationToken);
        }

        var accountIds = await _chatAgnosticService.GetChatMemberAccountIdsAsync(request.ChatId!, cancellationToken);
        var imagePreviewDto = existing is null
            ? _mapper.Map<ImagePreviewDto>(saved)
            : _mapper.Map<ImagePreviewDto>(existing) with { MessageId = request.MessageId, ChatId = request.ChatId };

        await Task.WhenAll([
            Task.WhenAll(accountIds.Select(accountId => _producer.PublishAsync(
                new Notification
                {
                    RecipientId = accountId,
                    ImagePreview = imagePreviewDto
                }, cancellationToken))),
            _messageCacheManager.ClearAsync(request.ChatId!)
        ]);

        return Unit.Value;
    }

    private Task<MessageServiceModel> SaveAsync(SetImagePreviewCommand request, CancellationToken cancellationToken)
    {
        return _messageAgnosticService.SaveImagePreviewAsync(
            request.MessageId!,
            request.ChatId!,
            request.Filename!,
            request.ImageFormat,
            request.Width,
            request.Height,
            request.FileStorageTypeId,
            cancellationToken: cancellationToken);
    }

    private Task RemoveExtraFileAsync(
        SetImagePreviewCommand request,
        ImagePreviewServiceModel existing,
        CancellationToken cancellationToken)
    {
        // The same file means the same report came twice, so the file is in use
        if (string.Equals(existing.Id, request.Filename, StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        return _removeImageProducer.PublishAsync(
            new RemoveImageRequest
            {
                Id = request.Filename,
                FileStorageTypeId = (int)request.FileStorageTypeId
            }, cancellationToken);
    }
}

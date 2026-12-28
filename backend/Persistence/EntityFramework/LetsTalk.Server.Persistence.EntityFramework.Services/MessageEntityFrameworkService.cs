using AutoMapper;
using LetsTalk.Server.Domain;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using LetsTalk.Server.Persistence.AgnosticServices.Models;
using LetsTalk.Server.Persistence.EntityFramework.Repository.Abstractions;
using LetsTalk.Server.Persistence.Enums;
using Microsoft.EntityFrameworkCore;

namespace LetsTalk.Server.Persistence.EntityFramework.Services;

public class MessageEntityFrameworkService(
    IMessageRepository messageRepository,
    IChatMessageStatusRepository chatMessageStatusRepository,
    ILinkPreviewRepository linkPreviewRepository,
    IEntityFactory entityFactory,
    IUnitOfWork unitOfWork,
    IMapper mapper,
    IEntityIdCodec codec) : IMessageAgnosticService
{
    private readonly IMessageRepository _messageRepository = messageRepository;
    private readonly IChatMessageStatusRepository _chatMessageStatusRepository = chatMessageStatusRepository;
    private readonly ILinkPreviewRepository _linkPreviewRepository = linkPreviewRepository;
    private readonly IEntityFactory _entityFactory = entityFactory;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IMapper _mapper = mapper;
    private readonly IEntityIdCodec _codec = codec;

    public async Task<MessageServiceModel> CreateMessageAsync(
        string senderId,
        string chatId,
        string text,
        string textHtml,
        bool emojisOnly,
        int emojiCount,
        string linkPreviewId,
        CancellationToken cancellationToken)
    {
        var message = new Message(
            _codec.Decode(EntityKind.Account, senderId),
            _codec.Decode(EntityKind.Chat, chatId),
            text,
            textHtml,
            emojisOnly,
            emojiCount,
            _codec.TryDecode(EntityKind.LinkPreview, linkPreviewId, out var linkPreviewIdInt) ? linkPreviewIdInt : null);
        await _messageRepository.CreateAsync(message, cancellationToken);
        await _unitOfWork.SaveAsync(cancellationToken);
        return _mapper.Map<MessageServiceModel>(await _messageRepository.GetByIdAsync(message.Id, cancellationToken));
    }

    public async Task<MessageServiceModel> CreateMessageAsync(
        string senderId,
        string chatId,
        string text,
        string textHtml,
        string imageId,
        int width,
        int height,
        ImageFormats imageFormat,
        FileStorageTypes fileStorageType,
        CancellationToken cancellationToken)
    {
        var image = _entityFactory.CreateImage(imageId, imageFormat, width, height, fileStorageType);

        var message = new Message(
            _codec.Decode(EntityKind.Account, senderId),
            _codec.Decode(EntityKind.Chat, chatId),
            text,
            textHtml,
            false,
            0,
            image: image);
        await _messageRepository.CreateAsync(message, cancellationToken);
        await _unitOfWork.SaveAsync(cancellationToken);

        return _mapper.Map<MessageServiceModel>(message);
    }

    public async Task<List<MessageServiceModel>> GetPagedAsync(
        string chatId,
        int pageIndex,
        int messagesPerPage,
        CancellationToken cancellationToken = default)
    {
        var messages = await _messageRepository.GetPagedAsync(
            _codec.Decode(EntityKind.Chat, chatId),
            pageIndex,
            messagesPerPage,
            cancellationToken);

        return _mapper.Map<List<MessageServiceModel>>(messages);
    }

    public async Task<MessageServiceModel> SetLinkPreviewAsync(
        string messageId,
        string chatId,
        string linkPreviewId,
        CancellationToken cancellationToken = default)
    {
        var linkPreview = await _linkPreviewRepository.GetByIdAsync(
            _codec.Decode(EntityKind.LinkPreview, linkPreviewId),
            cancellationToken);

        var message = await _messageRepository.GetByIdAsTrackingAsync(
            _codec.Decode(EntityKind.Message, messageId),
            cancellationToken);

        message.SetLinkPreview(linkPreview);
        await _unitOfWork.SaveAsync(cancellationToken);

        return _mapper.Map<MessageServiceModel>(message);
    }

    public async Task<MessageServiceModel> SetLinkPreviewAsync(
        string messageId,
        string chatId,
        string url,
        string title,
        string imageUrl,
        CancellationToken cancellationToken = default)
    {
        var linkPreview = _entityFactory.CreateLinkPreview(url, title, imageUrl);

        var message = await _messageRepository.GetByIdAsTrackingAsync(
            _codec.Decode(EntityKind.Message, messageId),
            cancellationToken);

        message.SetLinkPreview(linkPreview);
        await _unitOfWork.SaveAsync(cancellationToken);

        return _mapper.Map<MessageServiceModel>(message);
    }

    public Task MarkAsReadAsync(
        string chatId,
        string accountId,
        string messageId,
        CancellationToken cancellationToken)
    {
        return MarkAsReadAsync(
            _codec.Decode(EntityKind.Chat, chatId),
            _codec.Decode(EntityKind.Account, accountId),
            _codec.Decode(EntityKind.Message, messageId),
            cancellationToken);
    }

    public async Task<MessageServiceModel> SaveImagePreviewAsync(
        string messageId,
        string chatId,
        string filename,
        ImageFormats imageFormat,
        int width,
        int height,
        FileStorageTypes fileStorageType,
        CancellationToken cancellationToken = default)
    {
        var image = _entityFactory.CreateImage(filename, imageFormat, width, height, fileStorageType);
        var message = await _messageRepository.GetByIdAsTrackingAsync(
            _codec.Decode(EntityKind.Message, messageId),
            cancellationToken);
        message.SetImagePreview(image);

        await _unitOfWork.SaveAsync(cancellationToken);

        return _mapper.Map<MessageServiceModel>(message);
    }

    public async Task<string?> GetSenderIdAsync(
        string messageId,
        string chatId,
        CancellationToken cancellationToken = default)
    {
        if (!_codec.TryDecode(EntityKind.Message, messageId, out var messageIdAsInt)
            || !_codec.TryDecode(EntityKind.Chat, chatId, out var chatIdAsInt))
        {
            return null;
        }

        var senderId = await _messageRepository.GetSenderIdAsync(messageIdAsInt, chatIdAsInt, cancellationToken);

        return senderId is null ? null : _codec.Encode(EntityKind.Account, senderId.Value);
    }

    public async Task<ImagePreviewServiceModel?> GetImagePreviewAsync(
        string messageId,
        string chatId,
        CancellationToken cancellationToken = default)
    {
        if (!_codec.TryDecode(EntityKind.Message, messageId, out var messageIdAsInt)
            || !_codec.TryDecode(EntityKind.Chat, chatId, out var chatIdAsInt))
        {
            return null;
        }

        var image = await _messageRepository.GetImagePreviewAsync(messageIdAsInt, chatIdAsInt, cancellationToken);

        return image is null ? null : _mapper.Map<ImagePreviewServiceModel>(image);
    }

    private async Task MarkAsReadAsync(int chatId, int accountId, int messageId, CancellationToken cancellationToken = default)
    {
        var chatMessageStatus = _entityFactory.CreateChatMessageStatus(chatId, accountId, messageId);
        chatMessageStatus.MarkAsRead();
        await _chatMessageStatusRepository.CreateAsync(chatMessageStatus, cancellationToken);
        try
        {
            await _unitOfWork.SaveAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            chatMessageStatus = _entityFactory.CreateChatMessageStatus(chatId, accountId, messageId, true);
            chatMessageStatus.MarkAsRead();
            await _unitOfWork.SaveAsync(cancellationToken);
        }
    }
}

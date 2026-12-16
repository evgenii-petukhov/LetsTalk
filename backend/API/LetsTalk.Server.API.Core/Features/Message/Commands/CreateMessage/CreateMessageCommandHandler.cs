using AutoMapper;
using LetsTalk.Server.API.Models.Message;
using LetsTalk.Server.API.Core.Abstractions;
using LetsTalk.Server.API.Core.Models;
using LetsTalk.Server.Authentication.Client.Abstractions;
using LetsTalk.Server.Models.Dtos;
using LetsTalk.Server.Exceptions;
using LetsTalk.Server.Models.Kafka;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using LetsTalk.Server.Persistence.Enums;
using MediatR;
using LetsTalk.Server.API.Core.Commands;

namespace LetsTalk.Server.API.Core.Features.Message.Commands.CreateMessage;

public class CreateMessageCommandHandler(
    IChatAgnosticService chatAgnosticService,
    IHtmlGenerator htmlGenerator,
    IMapper mapper,
    IMessageCacheManager messageCacheManager,
    IMessageAgnosticService messageAgnosticService,
    ILinkPreviewAgnosticService linkPreviewAgnosticService,
    IChatCacheManager chatCacheManager,
    IProducer<Notification> notificationProducer,
    ILinkPreviewLauncher linkPreviewLauncher,
    IImageProcessingLauncher imageProcessingLauncher,
    IAuthenticationClient authenticationClient,
    IOfflineEmailDataBuilder offlineEmailDataBuilder
) : IRequestHandler<CreateMessageCommand, CreateMessageResponse>
{
    private readonly IChatAgnosticService _chatAgnosticService = chatAgnosticService;
    private readonly IHtmlGenerator _htmlGenerator = htmlGenerator;
    private readonly IMapper _mapper = mapper;
    private readonly IMessageCacheManager _messageCacheManager = messageCacheManager;
    private readonly IMessageAgnosticService _messageAgnosticService = messageAgnosticService;
    private readonly ILinkPreviewAgnosticService _linkPreviewAgnosticService = linkPreviewAgnosticService;
    private readonly IChatCacheManager _chatCacheManager = chatCacheManager;
    private readonly IProducer<Notification> _notificationProducer = notificationProducer;
    private readonly ILinkPreviewLauncher _linkPreviewLauncher = linkPreviewLauncher;
    private readonly IImageProcessingLauncher _imageProcessingLauncher = imageProcessingLauncher;
    private readonly IAuthenticationClient _authenticationClient = authenticationClient;
    private readonly IOfflineEmailDataBuilder _offlineEmailDataBuilder = offlineEmailDataBuilder;

    public async Task<CreateMessageResponse> Handle(CreateMessageCommand request, CancellationToken cancellationToken)
    {
        var validator = new CreateMessageCommandValidator(_chatAgnosticService);
        var validationResult = await validator.ValidateAsync(request, cancellationToken);

        if (!validationResult.IsValid)
        {
            throw new BadRequestException("Invalid request", validationResult);
        }

        var (html, url, emojisOnly, emojiCount) = _htmlGenerator.GetHtml(request.Text!);

        var linkPreviewId = string.IsNullOrWhiteSpace(url)
            ? null
            : await _linkPreviewAgnosticService.GetIdByUrlAsync(url, cancellationToken);

        var launchLinkPreview = !string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(linkPreviewId);
        var launchImageProcessing = request.Image != null;

        // The launchers work minutes later, long after the sender's access token has expired. They get a separate,
        // longer-lived token, requested before anything is saved so that a failure here leaves no half-sent message.
        var backgroundToken = launchLinkPreview || launchImageProcessing
            ? (await _authenticationClient.GenerateBackgroundTokenAsync(request.SenderId!)).token
            : null;

        var message = request.Image == null
            ? await _messageAgnosticService.CreateMessageAsync(
                request.SenderId!,
                request.ChatId!,
                request.Text!,
                html!,
                emojisOnly,
                emojiCount,
                linkPreviewId!,
                cancellationToken)
            : await _messageAgnosticService.CreateMessageAsync(
                request.SenderId!,
                request.ChatId!,
                request.Text!,
                html!,
                request.Image.Id!,
                request.Image.Width,
                request.Image.Height,
                (ImageFormats)request.Image.ImageFormat,
                (FileStorageTypes)request.Image.FileStorageTypeId,
                cancellationToken);

        await _messageCacheManager.ClearAsync(request.ChatId!);

        var messageDto = _mapper.Map<MessageDto>(message);

        var accountIds = await _chatAgnosticService.GetChatMemberAccountIdsAsync(request.ChatId!, cancellationToken);

        // Only the Notifications service knows who is connected, so the data for the email about a missed message
        // goes along for every recipient but the sender (spec 011, FR-006). One after the other: the reads share
        // the database context of the request.
        var emailData = new List<OfflineEmailData?>();
        foreach (var accountId in accountIds)
        {
            emailData.Add(accountId == request.SenderId
                ? null
                : await _offlineEmailDataBuilder.BuildAsync(
                    accountId,
                    request.SenderId!,
                    request.ChatId!,
                    cancellationToken));
        }

        await Task.WhenAll(
            Task.WhenAll(accountIds.Select((accountId, index) => _notificationProducer.PublishAsync(new Notification
            {
                RecipientId = accountId,
                Message = messageDto with
                {
                    IsMine = accountId == request.SenderId
                },
                RecipientEmail = emailData[index]?.RecipientEmail,
                SenderName = emailData[index]?.SenderName
            }, cancellationToken))),
            Task.WhenAll(accountIds.Select(_chatCacheManager.ClearAsync)),
            launchLinkPreview
                ? _linkPreviewLauncher.LaunchAsync(
                    messageDto.Id!,
                    url!,
                    request.ChatId!,
                    backgroundToken!,
                    cancellationToken)
                : Task.CompletedTask,
            launchImageProcessing
                ? _imageProcessingLauncher.LaunchAsync(
                    messageDto.Id!,
                    request.Image!.Id!,
                    request.ChatId!,
                    request.Image.FileStorageTypeId,
                    backgroundToken!,
                    cancellationToken)
                : Task.CompletedTask);

        return new CreateMessageResponse
        {
            Dto = messageDto,
            Url = url
        };
    }
}

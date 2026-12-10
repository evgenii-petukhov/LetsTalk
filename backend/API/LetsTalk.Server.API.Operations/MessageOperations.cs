using AutoMapper;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Core.Features.Message.Queries.GetMessages;
using LetsTalk.Server.API.Models.Message;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.API.Validation;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Models.Dtos;
using LetsTalk.Server.SignPackage.Abstractions;
using MediatR;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.API.Operations;

public sealed class MessageOperations(
    IMediator mediator,
    IMapper mapper,
    ISignPackageService signPackageService,
    IOptions<MessagingSettings> messagingSettings) : IMessageOperations
{
    public Task<List<MessageDto>> GetMessagesAsync(
        string accountId,
        string chatId,
        int page,
        CancellationToken cancellationToken) =>
        mediator.Send(
            new GetMessagesQuery(accountId, chatId, page, messagingSettings.Value.MessagesPerPage),
            cancellationToken);

    public async Task<MessageDto?> SendMessageAsync(
        string accountId,
        CreateMessageRequest request,
        CancellationToken cancellationToken)
    {
        await RequestValidation.ValidateAsync(
            new CreateMessageRequestValidator(signPackageService), request, cancellationToken);

        var command = mapper.Map<CreateMessageCommand>(request);
        command.SenderId = accountId;
        var response = await mediator.Send(command, cancellationToken);
        return response.Dto;
    }

    public Task MarkAsReadAsync(
        string accountId,
        string chatId,
        string messageId,
        CancellationToken cancellationToken) =>
        mediator.Send(
            new ReadMessageCommand
            {
                ChatId = chatId,
                AccountId = accountId,
                MessageId = messageId,
            },
            cancellationToken);
}

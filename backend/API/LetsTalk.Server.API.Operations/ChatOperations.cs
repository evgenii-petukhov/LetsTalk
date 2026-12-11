using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Core.Features.Chat.Queries.GetChats;
using LetsTalk.Server.API.Models.Chat;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.API.Validation;
using LetsTalk.Server.Models.Dtos;
using MediatR;

namespace LetsTalk.Server.API.Operations;

public sealed class ChatOperations(IMediator mediator) : IChatOperations
{
    public Task<List<ChatDto>> GetChatsAsync(string accountId, CancellationToken cancellationToken) =>
        mediator.Send(new GetChatsQuery(accountId), cancellationToken);

    public async Task<ChatDtoBase?> CreateIndividualChatAsync(
        string accountId,
        CreateIndividualChatRequest request,
        CancellationToken cancellationToken)
    {
        await RequestValidation.ValidateAsync(new CreateIndividualChatRequestValidator(), request, cancellationToken);

        var response = await mediator.Send(
            new CreateIndividualChatCommand(accountId, request.AccountId!), cancellationToken);
        return response.Dto;
    }
}

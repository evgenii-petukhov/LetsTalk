using HotChocolate;
using LetsTalk.Server.API.Core.Features.Account.Queries.GetAccounts;
using LetsTalk.Server.API.Core.Features.Chat.Queries.GetChats;
using LetsTalk.Server.API.Core.Features.Message.Queries.GetMessages;
using LetsTalk.Server.API.Core.Features.Profile.Queries.GetProfile;
using LetsTalk.Server.API.Core.Features.VideoCall.Queries.GetCallSettings;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Models.Dtos;
using MediatR;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.API.GraphQL;

/// <summary>
/// The reads of the REST controllers: each field sends the same MediatR query as its action (spec 007, FR-001).
/// </summary>
public sealed class Query
{
    public Task<List<AccountDto>> GetAccountsAsync(
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        IMediator mediator,
        CancellationToken cancellationToken) =>
        mediator.Send(new GetAccountsQuery(accountId), cancellationToken);

    public Task<List<ChatDto>> GetChatsAsync(
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        IMediator mediator,
        CancellationToken cancellationToken) =>
        mediator.Send(new GetChatsQuery(accountId), cancellationToken);

    public Task<List<MessageDto>> GetMessagesAsync(
        string chatId,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        IMediator mediator,
        IOptions<MessagingSettings> messagingSettings,
        CancellationToken cancellationToken,
        int page = 0) =>
        mediator.Send(
            new GetMessagesQuery(accountId, chatId, page, messagingSettings.Value.MessagesPerPage),
            cancellationToken);

    public Task<ProfileDto> GetProfileAsync(
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        IMediator mediator,
        CancellationToken cancellationToken) =>
        mediator.Send(new GetProfileQuery(accountId), cancellationToken);

    public Task<CallSettingsDto> GetCallSettingsAsync(
        IMediator mediator,
        CancellationToken cancellationToken) =>
        mediator.Send(new GetCallSettingsQuery(), cancellationToken);
}

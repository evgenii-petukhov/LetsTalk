using HotChocolate;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.GraphQL.Types.API;

/// <summary>
/// The reads of the REST controllers: each field calls the same operation as its action (spec 007, FR-001, FR-017).
/// The operations come through the constructor, so the schema does not depend on what is registered (plan D16).
/// </summary>
public sealed class Query(
    IAccountOperations accountOperations,
    IChatOperations chatOperations,
    IMessageOperations messageOperations,
    IProfileOperations profileOperations,
    ICallOperations callOperations)
{
    public Task<List<AccountDto>> GetAccountsAsync(
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        CancellationToken cancellationToken) =>
        accountOperations.GetAccountsAsync(accountId, cancellationToken);

    public Task<List<ChatDto>> GetChatsAsync(
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        CancellationToken cancellationToken) =>
        chatOperations.GetChatsAsync(accountId, cancellationToken);

    public Task<List<MessageDto>> GetMessagesAsync(
        string chatId,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        CancellationToken cancellationToken,
        int page = 0) =>
        messageOperations.GetMessagesAsync(accountId, chatId, page, cancellationToken);

    public Task<ProfileDto> GetProfileAsync(
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        CancellationToken cancellationToken) =>
        profileOperations.GetProfileAsync(accountId, cancellationToken);

    public Task<CallSettingsDto> GetCallSettingsAsync(CancellationToken cancellationToken) =>
        callOperations.GetCallSettingsAsync(cancellationToken);
}

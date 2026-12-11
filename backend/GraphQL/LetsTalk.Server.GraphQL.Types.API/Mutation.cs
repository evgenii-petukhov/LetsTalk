using HotChocolate;
using LetsTalk.Server.API.Models.Chat;
using LetsTalk.Server.API.Models.Message;
using LetsTalk.Server.API.Models.Profile;
using LetsTalk.Server.API.Models.VideoCall;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.GraphQL.Types.API;

/// <summary>
/// The writes of the REST controllers: each field calls the same operation as its action, which validates, maps and
/// sends the command (spec 007, FR-001, FR-017).
/// - A field with nothing to return answers <c>true</c> (a GraphQL field cannot be empty).
/// - The operations come through the constructor (plan D16: the schema must not depend on what is registered).
/// </summary>
public sealed class Mutation(
    IChatOperations chatOperations,
    IMessageOperations messageOperations,
    IProfileOperations profileOperations,
    ICallOperations callOperations)
{
    public async Task<ChatDtoBase> CreateIndividualChatAsync(
        CreateIndividualChatRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        CancellationToken cancellationToken) =>
        (await chatOperations.CreateIndividualChatAsync(accountId, input, cancellationToken))!;

    public async Task<MessageDto> SendMessageAsync(
        CreateMessageRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        CancellationToken cancellationToken) =>
        (await messageOperations.SendMessageAsync(accountId, input, cancellationToken))!;

    public async Task<bool> MarkAsReadAsync(
        string chatId,
        string messageId,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        CancellationToken cancellationToken)
    {
        await messageOperations.MarkAsReadAsync(accountId, chatId, messageId, cancellationToken);
        return true;
    }

    public Task<ProfileDto> UpdateProfileAsync(
        UpdateProfileRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        CancellationToken cancellationToken) =>
        profileOperations.UpdateProfileAsync(accountId, input, cancellationToken);

    public Task<StartOutgoingCallDto> StartOutgoingCallAsync(
        StartOutgoingCallRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        CancellationToken cancellationToken) =>
        callOperations.StartOutgoingCallAsync(accountId, input, cancellationToken);

    public async Task<bool> HandleIncomingCallAsync(
        HandleIncomingCallRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        CancellationToken cancellationToken)
    {
        await callOperations.HandleIncomingCallAsync(accountId, input, cancellationToken);
        return true;
    }

    public async Task<bool> LogConnectionEstablishedAsync(
        LogConnectionEstablishedRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        CancellationToken cancellationToken)
    {
        await callOperations.LogConnectionEstablishedAsync(accountId, input, cancellationToken);
        return true;
    }

    public async Task<bool> LogRtcErrorAsync(
        LogRtcErrorRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        CancellationToken cancellationToken)
    {
        await callOperations.LogRtcErrorAsync(accountId, input, cancellationToken);
        return true;
    }
}

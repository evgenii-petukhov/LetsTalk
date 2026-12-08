using AutoMapper;
using FluentValidation;
using HotChocolate;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Models.Chat;
using LetsTalk.Server.API.Models.Message;
using LetsTalk.Server.API.Models.Profile;
using LetsTalk.Server.API.Models.VideoCall;
using LetsTalk.Server.API.Validation;
using LetsTalk.Server.Exceptions;
using LetsTalk.Server.Models.Dtos;
using LetsTalk.Server.SignPackage.Abstractions;
using MediatR;

namespace LetsTalk.Server.API.GraphQL;

/// <summary>
/// The writes of the REST controllers: each field takes the same request model, checks it with the same validator
/// and sends the same MediatR command as its action (spec 007, FR-001).
/// A field with nothing to return answers <c>true</c> (a GraphQL field cannot be empty).
/// </summary>
public sealed class Mutation
{
    public async Task<ChatDtoBase> CreateIndividualChatAsync(
        CreateIndividualChatRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        await ValidateAsync(new CreateIndividualChatRequestValidator(), input, cancellationToken);

        var response = await mediator.Send(
            new CreateIndividualChatCommand(accountId, input.AccountId!), cancellationToken);
        return response.Dto!;
    }

    public async Task<MessageDto> SendMessageAsync(
        CreateMessageRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        IMediator mediator,
        IMapper mapper,
        ISignPackageService signPackageService,
        CancellationToken cancellationToken)
    {
        await ValidateAsync(new CreateMessageRequestValidator(signPackageService), input, cancellationToken);

        var command = mapper.Map<CreateMessageCommand>(input);
        command.SenderId = accountId;
        var response = await mediator.Send(command, cancellationToken);
        return response.Dto!;
    }

    public async Task<bool> MarkAsReadAsync(
        string chatId,
        string messageId,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var command = new ReadMessageCommand
        {
            ChatId = chatId,
            AccountId = accountId,
            MessageId = messageId,
        };
        await mediator.Send(command, cancellationToken);
        return true;
    }

    public async Task<ProfileDto> UpdateProfileAsync(
        UpdateProfileRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        IMediator mediator,
        IMapper mapper,
        ISignPackageService signPackageService,
        CancellationToken cancellationToken)
    {
        await ValidateAsync(new UpdateProfileRequestValidator(signPackageService), input, cancellationToken);

        var command = mapper.Map<UpdateProfileCommand>(input);
        command.AccountId = accountId;
        return await mediator.Send(command, cancellationToken);
    }

    public Task<StartOutgoingCallDto> StartOutgoingCallAsync(
        StartOutgoingCallRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        IMediator mediator,
        CancellationToken cancellationToken) =>
        mediator.Send(
            new StartOutgoingCallCommand(
                accountId,
                input.ChatId!,
                input.Offer!,
                input.IceGatheringElapsedMs,
                input.IceGatheringCollectedAll,
                input.ConnectionDiagnostics!),
            cancellationToken);

    public async Task<bool> HandleIncomingCallAsync(
        HandleIncomingCallRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var command = new HandleIncomingCallCommand(
            input.CallId!,
            accountId,
            input.ChatId!,
            input.Answer!,
            input.IceGatheringElapsedMs,
            input.IceGatheringCollectedAll,
            input.ConnectionDiagnostics!);
        await mediator.Send(command, cancellationToken);
        return true;
    }

    public async Task<bool> LogConnectionEstablishedAsync(
        LogConnectionEstablishedRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var command = new LogConnectionEstablishedCommand(
            input.CallId!,
            accountId,
            input.ChatId!,
            input.ConnectionDiagnostics!);
        await mediator.Send(command, cancellationToken);
        return true;
    }

    public async Task<bool> LogRtcErrorAsync(
        LogRtcErrorRequest input,
        [GlobalState(GraphQLStateKeys.AccountId)] string accountId,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var command = new LogRtcErrorCommand(
            input.CallId!,
            accountId,
            input.ChatId!,
            input.ConnectionDiagnostics!,
            input.ErrorType,
            input.Error!,
            input.ErrorMessage!,
            input.StackTrace!);
        await mediator.Send(command, cancellationToken);
        return true;
    }

    private static async Task ValidateAsync<T>(
        AbstractValidator<T> validator,
        T request,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);

        if (!result.IsValid)
        {
            throw new BadRequestException("Invalid request", result);
        }
    }
}

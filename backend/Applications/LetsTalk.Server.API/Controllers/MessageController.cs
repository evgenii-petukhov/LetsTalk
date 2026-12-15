using AutoMapper;
using LetsTalk.Server.API.Attributes;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Models.Message;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.Models.Dtos;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace LetsTalk.Server.API.Controllers;

/// <summary>
/// The message routes.
/// - The mirrored ones call the operations that GraphQL also calls (spec 007, FR-017).
/// - The preview callbacks send their commands themselves (they have no mirror: services call them, FR-002).
/// </summary>
[Route("api/[controller]")]
public class MessageController(
    IMessageOperations messageOperations,
    IMediator mediator,
    IMapper mapper) : ApiController
{
    private readonly IMessageOperations _messageOperations = messageOperations;
    private readonly IMediator _mediator = mediator;
    private readonly IMapper _mapper = mapper;

    [MirroredInGraphQL]
    [HttpGet("{chatId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<MessageDto>>> GetAsync(
        string chatId,
        [FromQuery(Name="page")] int pageIndex = 0,
        CancellationToken cancellationToken = default)
    {
        var messageDtos = await _messageOperations.GetMessagesAsync(GetAccountId(), chatId, pageIndex, cancellationToken);
        return Ok(messageDtos);
    }

    [MirroredInGraphQL]
    [HttpPost]
    public async Task<ActionResult<MessageDto>> PostAsync(
        CreateMessageRequest request,
        CancellationToken cancellationToken)
    {
        var messageDto = await _messageOperations.SendMessageAsync(GetAccountId(), request, cancellationToken);
        return Ok(messageDto);
    }

    [MirroredInGraphQL]
    [HttpPatch("MarkAsRead")]
    public async Task<ActionResult> MarkAsReadAsync(
        string chatId,
        string messageId,
        CancellationToken cancellationToken)
    {
        await _messageOperations.MarkAsReadAsync(GetAccountId(), chatId, messageId, cancellationToken);
        return Ok();
    }

    [BackgroundCredentialOnly]
    [HttpPatch("SetLinkPreview")]
    public async Task<ActionResult> SetLinkPreviewAsync(
        SetLinkPreviewRequest request,
        CancellationToken cancellationToken)
    {
        var cmd = _mapper.Map<SetLinkPreviewCommand>(request);
        // Never from the body: the handler compares it with the sender of the message
        cmd.AccountId = GetAccountId();
        await _mediator.Send(cmd, cancellationToken);
        return Ok();
    }

    [BackgroundCredentialOnly]
    [HttpPatch("SetImagePreview")]
    public async Task<ActionResult> SetImagePreviewAsync(
        SetImagePreviewRequest request,
        CancellationToken cancellationToken)
    {
        var cmd = _mapper.Map<SetImagePreviewCommand>(request);
        // Never from the body: the handler compares it with the sender of the message
        cmd.AccountId = GetAccountId();
        await _mediator.Send(cmd, cancellationToken);
        return Ok();
    }
}

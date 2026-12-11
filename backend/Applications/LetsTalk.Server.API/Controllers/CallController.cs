using LetsTalk.Server.API.Attributes;
using LetsTalk.Server.API.Models.VideoCall;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.Models.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace LetsTalk.Server.API.Controllers;

[Route("api/[controller]")]
public class CallController(
    ICallOperations callOperations) : ApiController
{
    private readonly ICallOperations _callOperations = callOperations;

    [MirroredInGraphQL]
    [HttpGet("CallSettings")]
    public async Task<ActionResult<CallSettingsDto>> GetCallSettingsAsync(
        CancellationToken cancellationToken)
    {
        var settings = await _callOperations.GetCallSettingsAsync(cancellationToken);
        return Ok(settings);
    }

    [MirroredInGraphQL]
    [HttpPost("StartOutgoingCall")]
    public async Task<ActionResult<StartOutgoingCallDto>> StartOutgoingCallAsync(
        StartOutgoingCallRequest request,
        CancellationToken cancellationToken)
    {
        var dto = await _callOperations.StartOutgoingCallAsync(GetAccountId(), request, cancellationToken);
        return Ok(dto);
    }

    [MirroredInGraphQL]
    [HttpPost("HandleIncomingCall")]
    public async Task<ActionResult> HandleIncomingCallAsync(
        HandleIncomingCallRequest request,
        CancellationToken cancellationToken)
    {
        await _callOperations.HandleIncomingCallAsync(GetAccountId(), request, cancellationToken);
        return Ok();
    }

    [MirroredInGraphQL]
    [HttpPost("LogConnectionEstablished")]
    public async Task<ActionResult> LogConnectionEstablishedAsync(
        LogConnectionEstablishedRequest request,
        CancellationToken cancellationToken)
    {
        await _callOperations.LogConnectionEstablishedAsync(GetAccountId(), request, cancellationToken);
        return Ok();
    }

    [MirroredInGraphQL]
    [HttpPost("LogRtcError")]
    public async Task<ActionResult> LogRtcErrorAsync(
        LogRtcErrorRequest request,
        CancellationToken cancellationToken)
    {
        await _callOperations.LogRtcErrorAsync(GetAccountId(), request, cancellationToken);
        return Ok();
    }
}

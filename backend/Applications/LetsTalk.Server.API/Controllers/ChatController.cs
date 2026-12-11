using LetsTalk.Server.API.Attributes;
using LetsTalk.Server.API.Models.Chat;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.Models.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace LetsTalk.Server.API.Controllers;

[Route("api/[controller]")]
public class ChatController(
    IChatOperations chatOperations) : ApiController
{
    private readonly IChatOperations _chatOperations = chatOperations;

    [MirroredInGraphQL]
    [HttpGet]
    public async Task<ActionResult<List<ChatDto>>> GetAsync(CancellationToken cancellationToken)
    {
        var result = await _chatOperations.GetChatsAsync(GetAccountId(), cancellationToken);
        return Ok(result);
    }

    [MirroredInGraphQL]
    [HttpPost]
    public async Task<ActionResult<ChatDtoBase>> PostAsync(CreateIndividualChatRequest request, CancellationToken cancellationToken)
    {
        var result = await _chatOperations.CreateIndividualChatAsync(GetAccountId(), request, cancellationToken);
        return Ok(result);
    }
}

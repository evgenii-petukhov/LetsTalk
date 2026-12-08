using LetsTalk.Server.API.Core.Features.Account.Queries.GetAccounts;
using LetsTalk.Server.Models.Dtos;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using LetsTalk.Server.API.Attributes;

namespace LetsTalk.Server.API.Controllers;

[Route("api/[controller]")]
public class AccountController(
    IMediator mediator) : ApiController
{
    private readonly IMediator _mediator = mediator;

    [MirroredInGraphQL]
    [HttpGet]
    public async Task<ActionResult<List<AccountDto>>> GetAsync(CancellationToken cancellationToken)
    {
        var accountId = GetAccountId();
        var query = new GetAccountsQuery(accountId);
        var result = await _mediator.Send(query, cancellationToken);
        return Ok(result);
    }
}

using LetsTalk.Server.API.Attributes;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.Models.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace LetsTalk.Server.API.Controllers;

[Route("api/[controller]")]
public class AccountController(
    IAccountOperations accountOperations) : ApiController
{
    private readonly IAccountOperations _accountOperations = accountOperations;

    [MirroredInGraphQL]
    [HttpGet]
    public async Task<ActionResult<List<AccountDto>>> GetAsync(CancellationToken cancellationToken)
    {
        var result = await _accountOperations.GetAccountsAsync(GetAccountId(), cancellationToken);
        return Ok(result);
    }
}

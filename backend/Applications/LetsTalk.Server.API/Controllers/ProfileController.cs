using LetsTalk.Server.API.Attributes;
using LetsTalk.Server.API.Models.Profile;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.Models.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace LetsTalk.Server.API.Controllers;

[Route("api/[controller]")]
public class ProfileController(
    IProfileOperations profileOperations) : ApiController
{
    private readonly IProfileOperations _profileOperations = profileOperations;

    [MirroredInGraphQL]
    [HttpGet]
    public async Task<ActionResult<ProfileDto>> GetProfileAsync(CancellationToken cancellationToken)
    {
        var result = await _profileOperations.GetProfileAsync(GetAccountId(), cancellationToken);
        return Ok(result);
    }

    [MirroredInGraphQL]
    [HttpPut]
    public async Task<ActionResult<ProfileDto>> PutAsync(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var result = await _profileOperations.UpdateProfileAsync(GetAccountId(), request, cancellationToken);
        return Ok(result);
    }
}

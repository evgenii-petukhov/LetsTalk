using LetsTalk.Server.API.Models.Profile;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.Operations.Abstractions;

public interface IProfileOperations
{
    /// <summary>The profile of the signed-in account.</summary>
    Task<ProfileDto> GetProfileAsync(string accountId, CancellationToken cancellationToken);

    /// <summary>Changes the profile of the signed-in account; an invalid request throws a <c>BadRequestException</c>.</summary>
    Task<ProfileDto> UpdateProfileAsync(string accountId, UpdateProfileRequest request, CancellationToken cancellationToken);
}

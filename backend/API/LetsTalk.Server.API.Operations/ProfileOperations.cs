using AutoMapper;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Core.Features.Profile.Queries.GetProfile;
using LetsTalk.Server.API.Models.Profile;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.API.Validation;
using LetsTalk.Server.Models.Dtos;
using LetsTalk.Server.SignPackage.Abstractions;
using MediatR;

namespace LetsTalk.Server.API.Operations;

public sealed class ProfileOperations(
    IMediator mediator,
    IMapper mapper,
    ISignPackageService signPackageService) : IProfileOperations
{
    public Task<ProfileDto> GetProfileAsync(string accountId, CancellationToken cancellationToken) =>
        mediator.Send(new GetProfileQuery(accountId), cancellationToken);

    public async Task<ProfileDto> UpdateProfileAsync(
        string accountId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        await RequestValidation.ValidateAsync(
            new UpdateProfileRequestValidator(signPackageService), request, cancellationToken);

        var command = mapper.Map<UpdateProfileCommand>(request);
        command.AccountId = accountId;
        return await mediator.Send(command, cancellationToken);
    }
}

using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.GraphQL.Types;

public sealed class ProfileType : ObjectType<ProfileDto>
{
    protected override void Configure(IObjectTypeDescriptor<ProfileDto> descriptor) => descriptor.Name("Profile");
}

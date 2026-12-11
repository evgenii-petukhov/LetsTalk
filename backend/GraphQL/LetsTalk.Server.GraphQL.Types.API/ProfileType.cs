using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.GraphQL.Types.API;

public sealed class ProfileType : ObjectType<ProfileDto>
{
    protected override void Configure(IObjectTypeDescriptor<ProfileDto> descriptor) => descriptor.Name("Profile");
}

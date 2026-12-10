using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.GraphQL.Types.API;

public sealed class StartOutgoingCallResultType : ObjectType<StartOutgoingCallDto>
{
    protected override void Configure(IObjectTypeDescriptor<StartOutgoingCallDto> descriptor) =>
        descriptor.Name("StartOutgoingCallResult");
}

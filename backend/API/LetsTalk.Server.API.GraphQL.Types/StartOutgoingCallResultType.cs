using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.GraphQL.Types;

public sealed class StartOutgoingCallResultType : ObjectType<StartOutgoingCallDto>
{
    protected override void Configure(IObjectTypeDescriptor<StartOutgoingCallDto> descriptor) =>
        descriptor.Name("StartOutgoingCallResult");
}

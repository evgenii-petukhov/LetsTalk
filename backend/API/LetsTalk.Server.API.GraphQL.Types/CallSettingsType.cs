using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.GraphQL.Types;

public sealed class CallSettingsType : ObjectType<CallSettingsDto>
{
    protected override void Configure(IObjectTypeDescriptor<CallSettingsDto> descriptor) => descriptor.Name("CallSettings");
}

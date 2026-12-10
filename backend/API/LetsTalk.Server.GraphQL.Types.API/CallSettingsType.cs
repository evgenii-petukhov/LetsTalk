using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.GraphQL.Types.API;

public sealed class CallSettingsType : ObjectType<CallSettingsDto>
{
    protected override void Configure(IObjectTypeDescriptor<CallSettingsDto> descriptor) => descriptor.Name("CallSettings");
}

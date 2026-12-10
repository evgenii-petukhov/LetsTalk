using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.GraphQL.Types.API;

public sealed class ChatType : ObjectType<ChatDto>
{
    protected override void Configure(IObjectTypeDescriptor<ChatDto> descriptor) => descriptor.Name("Chat");
}

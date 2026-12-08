using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.GraphQL.Types;

public sealed class MessageType : ObjectType<MessageDto>
{
    protected override void Configure(IObjectTypeDescriptor<MessageDto> descriptor) => descriptor.Name("Message");
}

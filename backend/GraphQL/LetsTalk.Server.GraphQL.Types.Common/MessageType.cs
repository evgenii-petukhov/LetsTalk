using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.GraphQL.Types.Common;

public sealed class MessageType : ObjectType<MessageDto>
{
    protected override void Configure(IObjectTypeDescriptor<MessageDto> descriptor) => descriptor.Name("Message");
}

using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.GraphQL.Types.API;

public sealed class ChatReferenceType : ObjectType<ChatDtoBase>
{
    protected override void Configure(IObjectTypeDescriptor<ChatDtoBase> descriptor) => descriptor.Name("ChatReference");
}

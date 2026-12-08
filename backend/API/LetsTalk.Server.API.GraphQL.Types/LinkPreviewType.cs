using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.GraphQL.Types;

public sealed class LinkPreviewType : ObjectType<LinkPreviewDto>
{
    protected override void Configure(IObjectTypeDescriptor<LinkPreviewDto> descriptor) => descriptor.Name("LinkPreview");
}

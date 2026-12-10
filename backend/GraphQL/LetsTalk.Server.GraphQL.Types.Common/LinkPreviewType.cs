using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.GraphQL.Types.Common;

public sealed class LinkPreviewType : ObjectType<LinkPreviewDto>
{
    protected override void Configure(IObjectTypeDescriptor<LinkPreviewDto> descriptor) => descriptor.Name("LinkPreview");
}

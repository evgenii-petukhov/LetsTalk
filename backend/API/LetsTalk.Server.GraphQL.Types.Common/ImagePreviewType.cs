using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.GraphQL.Types.Common;

public sealed class ImagePreviewType : ObjectType<ImagePreviewDto>
{
    protected override void Configure(IObjectTypeDescriptor<ImagePreviewDto> descriptor) => descriptor.Name("ImagePreview");
}

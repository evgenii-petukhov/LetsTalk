using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.GraphQL.Types;

public sealed class ImagePreviewType : ObjectType<ImagePreviewDto>
{
    protected override void Configure(IObjectTypeDescriptor<ImagePreviewDto> descriptor) => descriptor.Name("ImagePreview");
}

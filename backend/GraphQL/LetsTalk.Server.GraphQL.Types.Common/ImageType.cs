using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.GraphQL.Types.Common;

public sealed class ImageType : ObjectType<ImageDto>
{
    protected override void Configure(IObjectTypeDescriptor<ImageDto> descriptor) => descriptor.Name("Image");
}

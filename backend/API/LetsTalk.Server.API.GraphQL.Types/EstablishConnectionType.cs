using HotChocolate.Types;
using LetsTalk.Server.Models.Kafka;

namespace LetsTalk.Server.API.GraphQL.Types;

public sealed class EstablishConnectionType : ObjectType<EstablishConnectionRequest>
{
    protected override void Configure(IObjectTypeDescriptor<EstablishConnectionRequest> descriptor) => descriptor.Name("EstablishConnection");
}

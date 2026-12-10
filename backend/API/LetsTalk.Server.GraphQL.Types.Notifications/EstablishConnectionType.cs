using HotChocolate.Types;
using LetsTalk.Server.Models.Kafka;

namespace LetsTalk.Server.GraphQL.Types.Notifications;

public sealed class EstablishConnectionType : ObjectType<EstablishConnectionRequest>
{
    protected override void Configure(IObjectTypeDescriptor<EstablishConnectionRequest> descriptor) => descriptor.Name("EstablishConnection");
}

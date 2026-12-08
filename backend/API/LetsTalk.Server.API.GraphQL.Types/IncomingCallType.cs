using HotChocolate.Types;
using LetsTalk.Server.Models.Kafka;

namespace LetsTalk.Server.API.GraphQL.Types;

public sealed class IncomingCallType : ObjectType<IncomingCallRequest>
{
    protected override void Configure(IObjectTypeDescriptor<IncomingCallRequest> descriptor) => descriptor.Name("IncomingCall");
}

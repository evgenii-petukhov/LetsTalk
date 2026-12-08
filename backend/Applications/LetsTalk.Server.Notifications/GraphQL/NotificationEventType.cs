using HotChocolate.Types;
using LetsTalk.Server.API.GraphQL.Types;

namespace LetsTalk.Server.Notifications.GraphQL;

/// <summary>The five kinds of notification; the client tells them apart by <c>__typename</c> (spec 007, FR-004).</summary>
public sealed class NotificationEventType : UnionType
{
    protected override void Configure(IUnionTypeDescriptor descriptor)
    {
        descriptor.Name("NotificationEvent");
        descriptor.Type<MessageType>();
        descriptor.Type<LinkPreviewType>();
        descriptor.Type<ImagePreviewType>();
        descriptor.Type<IncomingCallType>();
        descriptor.Type<EstablishConnectionType>();
    }
}

using HotChocolate.Execution.Configuration;
using LetsTalk.Server.GraphQL.Types.Common;
using Microsoft.Extensions.DependencyInjection;

namespace LetsTalk.Server.GraphQL.Types.API;

public static class ApiSchemaRequestExecutorBuilderExtensions
{
    /// <summary>
    /// Everything the schema file shows: root types, inputs and output types. The API and the schema tool both call it,
    /// so the file cannot differ from what is served (spec 007, D16).
    /// </summary>
    public static IRequestExecutorBuilder AddApiSchema(this IRequestExecutorBuilder builder) =>
        builder
            .AddQueryType<Query>()
            .AddMutationType<Mutation>()
            .AddInputTypes()
            .AddType<AccountType>()
            .AddType<CallSettingsType>()
            .AddType<ChatReferenceType>()
            .AddType<ChatType>()
            .AddType<ImageType>()
            .AddType<ImagePreviewType>()
            .AddType<LinkPreviewType>()
            .AddType<MessageType>()
            .AddType<ProfileType>()
            .AddType<StartOutgoingCallResultType>();
}

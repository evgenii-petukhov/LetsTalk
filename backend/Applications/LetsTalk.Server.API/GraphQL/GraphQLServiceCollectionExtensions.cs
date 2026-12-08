using HotChocolate.AspNetCore;
using LetsTalk.Server.API.GraphQL.Types;
using LetsTalk.Server.Configuration.Validation;
using Microsoft.AspNetCore.Mvc;

namespace LetsTalk.Server.API.GraphQL;

/// <summary>
/// The GraphQL endpoint of the API, present only in GraphQL mode, where it replaces the REST actions it mirrors
/// (spec 007, FR-014).
/// </summary>
public static class GraphQLServiceCollectionExtensions
{
    private const string Path = "/graphql";
    private const int MaxExecutionDepth = 6;

    public static IServiceCollection AddGraphQLApi(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment)
    {
        if (!ApiModes.IsGraphQL(configuration))
        {
            return services;
        }

        services.Configure<MvcOptions>(options => options.Conventions.Add(new RemoveMirroredActionsConvention()));

        services.AddGraphQLServer()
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
            .AddType<StartOutgoingCallResultType>()
            .AddHttpRequestInterceptor<AuthenticatedRequestInterceptor>()
            .AddApplicationService<ILoggerFactory>()
            .AddErrorFilter(provider => new ExceptionErrorFilter(
                isDevelopment,
                provider.GetRequiredService<ILoggerFactory>().CreateLogger<ExceptionErrorFilter>()))
            .ModifyRequestOptions(options => options.IncludeExceptionDetails = isDevelopment)
            .DisableIntrospection(!isDevelopment)
            // The developer page introspects deeper than the limit, and only Development serves it
            .AddMaxExecutionDepthRule(MaxExecutionDepth, skipIntrospectionFields: isDevelopment)
            .ModifyServerOptions(options =>
            {
                // A link or another safe-method request must not run anything (spec 007, FR-009)
                options.EnableGetRequests = false;
                options.EnableQueryRequests = false;
                options.EnableMultipartRequests = false;
                options.EnableSchemaRequests = false;
                options.EnableSchemaFileSupport = false;
                options.Batching = AllowedBatching.None;
                options.Tool.Enable = isDevelopment;
            });

        return services;
    }

    public static WebApplication MapGraphQLApi(this WebApplication app)
    {
        if (ApiModes.IsGraphQL(app.Configuration))
        {
            app.MapGraphQL(Path);
        }

        return app;
    }
}

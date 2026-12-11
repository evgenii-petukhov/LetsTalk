using LetsTalk.Server.GraphQL.Types.API;
using LetsTalk.Server.GraphQL.Types.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// Without a command the host would only wait for Ctrl+C
if (!args.IsGraphQLCommand())
{
    Console.Error.WriteLine("Usage, from the repository root, once per schema (api, notifications):");
    Console.Error.WriteLine(
        "  dotnet run --project backend/GraphQL/LetsTalk.Server.GraphQL.Codegen" +
        " -- schema export --schema-name api --output schemas/api.graphql");
    return 1;
}

return await CreateHostBuilder().RunWithGraphQLCommandsAsync(args);

// The two schemas, built by the same methods as in the services (spec 007, D10, D16).
// Unlike the migration tool, the host reads no settings file or environment variable: the schema depends on code only.
static IHostBuilder CreateHostBuilder()
{
    return new HostBuilder()
        .ConfigureServices(services =>
        {
            services.AddGraphQLServer("api").AddApiSchema();
            services.AddGraphQLServer("notifications").AddNotificationsSchema();
        });
}

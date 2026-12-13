using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using LetsTalk.Server.Persistence.MongoDB.Services;
using LetsTalk.Server.Persistence.EntityFramework.Services;
using LetsTalk.Server.Persistence.CosmosDB.Services;
using System.Reflection;

namespace LetsTalk.Server.Persistence.AgnosticServices;

public static class PersistenceAgnosticServiceCollectionExtensions
{
    public static async Task<IServiceCollection> AddPersistenceAgnosticServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        switch (GetDatabaseMode(configuration))
        {
            case "mongodb":
                await services.AddMongoDBServices(configuration);
                break;
            case "cosmosdb":
                await services.AddCosmosDBServices(configuration);
                break;
            default:
                services.AddEntityFrameworkServices(configuration);
                break;
        }

        return services;
    }

    // The assembly with the AutoMapper profiles of the database provider selected by Features:DatabaseMode
    public static Assembly GetMappingProfilesAssembly(IConfiguration configuration)
    {
        return GetDatabaseMode(configuration) switch
        {
            "mongodb" => typeof(MongoDBServiceCollectionExtensions).Assembly,
            "cosmosdb" => typeof(CosmosDBServiceCollectionExtensions).Assembly,
            _ => typeof(EntityFrameworkMySqlServiceCollectionExtensions).Assembly
        };
    }

    // The case is ignored; "mysql", an absent value and any other value select MySQL
    private static string? GetDatabaseMode(IConfiguration configuration) =>
        configuration.GetValue<string>("Features:DatabaseMode")?.ToLowerInvariant();
}

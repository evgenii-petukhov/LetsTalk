using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using LetsTalk.Server.Persistence.MongoDB.Repository;
using SimpleMongoMigrations;

namespace LetsTalk.Server.Persistence.MongoDB.Services;

public static class MongoDBServiceCollectionExtensions
{
    public static async Task<IServiceCollection> AddMongoDBServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IAccountIdFormat, MongoDBAccountIdFormat>();
        services.AddScoped<IMessageAgnosticService, MessageMongoDBService>();
        services.AddScoped<IAccountAgnosticService, AccountMongoDBService>();
        services.AddScoped<IProfileAgnosticService, ProfileMongoDBService>();
        services.AddScoped<IChatAgnosticService, ChatMongoDBService>();
        services.AddScoped<ILinkPreviewAgnosticService, LinkPreviewMongoDBService>();

        services.AddMongoDBRepository(configuration);

        await MigrationEngineBuilder
            .Create()
            .WithConnectionString(configuration.GetMongoDBConnectionString())
            .WithDatabase(configuration.GetValue<string>("MongoDB:DatabaseName")!)
            .WithAssembly(Assembly.GetExecutingAssembly())
            .Build()
            .RunAsync(default);

        return services;
    }
}

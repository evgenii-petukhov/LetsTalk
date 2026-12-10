using LetsTalk.Server.API.Operations.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace LetsTalk.Server.API.Operations;

public static class ApiOperationsServiceCollectionExtensions
{
    /// <summary>The operations that the controllers and the GraphQL resolvers call (spec 007, FR-017).</summary>
    public static IServiceCollection AddApiOperations(this IServiceCollection services)
    {
        services.AddScoped<IAccountOperations, AccountOperations>();
        services.AddScoped<IChatOperations, ChatOperations>();
        services.AddScoped<IMessageOperations, MessageOperations>();
        services.AddScoped<IProfileOperations, ProfileOperations>();
        services.AddScoped<ICallOperations, CallOperations>();

        return services;
    }
}

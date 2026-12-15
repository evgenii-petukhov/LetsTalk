using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Configuration.Validation;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using LetsTalk.Server.Persistence.EntityFramework.Repository;

namespace LetsTalk.Server.Persistence.EntityFramework.Services;

public static class EntityFrameworkMySqlServiceCollectionExtensions
{
    public static IServiceCollection AddEntityFrameworkServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddValidatedSettings<EntityIdSettings, EntityIdSettingsValidator>(configuration, EntityIdSettingsValidator.Section);
        services.AddSingleton<IEntityIdCodec, EntityIdCodec>();
        services.AddSingleton<IAccountIdFormat, EntityAccountIdFormat>();
        services.AddScoped<IMessageAgnosticService, MessageEntityFrameworkService>();
        services.AddScoped<IAccountAgnosticService, AccountEntityFrameworkService>();
        services.AddScoped<IProfileAgnosticService, ProfileEntityFrameworkService>();
        services.AddScoped<IChatAgnosticService, ChatEntityFrameworkService>();
        services.AddScoped<ILinkPreviewAgnosticService, LinkPreviewEntityFrameworkService>();
        services.AddPersistenceRepositoryServices(configuration);

        return services;
    }
}

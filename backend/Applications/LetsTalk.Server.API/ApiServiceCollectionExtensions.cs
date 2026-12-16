using LetsTalk.Server.Authentication.Client;
using LetsTalk.Server.Configuration;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Configuration.Validation;
using LetsTalk.Server.API.Core;
using LetsTalk.Server.API.GraphQL;
using LetsTalk.Server.API.Operations;
using LetsTalk.Server.Cors;
using LetsTalk.Server.Email;
using LetsTalk.Server.KeepAlive;
using LetsTalk.Server.Logging;
using LetsTalk.Server.SignPackage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.OpenApi;

namespace LetsTalk.Server.API;

public static class ApiServiceCollectionExtensions
{
    public static async Task<IServiceCollection> AddApiServices(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment = false)
    {
        await services.AddCoreServices(configuration);
        services.AddLoggingServices();
        services.AddKeepAlive(configuration);
        services.AddEmail(configuration, isDevelopment);
        services.AddAuthenticationClientServices(configuration);
        services.AddSignPackageServices(configuration);
        services.AddApiOperations();
        services.AddControllers();
        services.AddCredentialedCors(configuration);
        services.AddSwaggerGen(c =>
        {
            var securityScheme = new OpenApiSecurityScheme
            {
                Name = "JWT Authentication",
                Description = "Enter JWT Bearer token **_only_**",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.Http,
                Scheme = "bearer", // must be lower case
                BearerFormat = "JWT"
            };
            c.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, securityScheme);
        });
        services.AddValidatedSettings<MessagingSettings, MessagingSettingsValidator>(configuration, MessagingSettingsValidator.Section);
        services.AddValidatedSettings<SecuritySettings, SecuritySettingsValidator>(configuration, SecuritySettingsValidator.Section);
        services.AddAuthCookieSettings(configuration);
        services.AddValidatedSettings<FeaturesSettings, FeaturesSettingsValidator>(configuration, FeaturesSettingsValidator.Section);
        services.AddGraphQLApi(configuration, isDevelopment);

        return services;
    }
}

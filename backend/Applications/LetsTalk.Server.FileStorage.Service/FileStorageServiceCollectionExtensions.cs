using LetsTalk.Server.Authentication.Client;
using LetsTalk.Server.Configuration;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Configuration.Validation;
using LetsTalk.Server.Persistence.Enums;
using LetsTalk.Server.FileStorage.Service.Abstractions;
using LetsTalk.Server.FileStorage.Service.GrpcInterceptors;
using LetsTalk.Server.FileStorage.Service.Services;
using LetsTalk.Server.Logging;
using LetsTalk.Server.FileStorage.AgnosticServices;
using LetsTalk.Server.ImageProcessing.ImageResizeEngine;
using System.Reflection;
using LetsTalk.Server.FileStorage.Service.Services.Cache;
using LetsTalk.Server.Cors;
using LetsTalk.Server.DependencyInjection;
using LetsTalk.Server.SignPackage;
using LetsTalk.Server.Persistence.Redis;
using MassTransit;
using LetsTalk.Server.Models.Kafka;
using System.Net.Mime;
using LetsTalk.Server.Messaging;

namespace LetsTalk.Server.FileStorage.Service;

public static class FileStorageServiceCollectionExtensions
{
    public static IServiceCollection AddFileStorageServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddCredentialedCors(configuration, "grpc-status", "grpc-message", "grpc-status-details-bin");
        services.AddGrpc(options => options.Interceptors.Add<JwtInterceptor>());
        services.AddGrpcReflection();
        services.AddScoped<IImageStorageService, ImageStorageService>();
        services.AddScoped<IImageValidationService, ImageValidationService>();
        services.AddAuthenticationClientServices(configuration);
        services.AddLoggingServices();
        services.AddImageResizeEngineServices();
        services.AddFileStorageSettings(
            configuration,
            requireBasePath: FileStorageMode.Of(configuration) == FileStorageTypes.Local);
        services.AddValidatedSettings<ImageConstraints, ImageConstraintsValidator>(configuration, ImageConstraintsValidator.Section);
        services.AddAuthCookieSettings(configuration);
        services.AddAutoMapper(
            cfg =>
            {
                cfg.LicenseKey = configuration.GetValue<string>("AutoMapper:LicenseKey");
            },
            Assembly.GetExecutingAssembly());
        services.AddConsumerRetrySettings(configuration);
        services.AddDeadLetterProducer(configuration);
        services.AddMassTransit(x =>
        {
            if (configuration.GetValue<string>("Features:EventBrokerMode") == "aws")
            {
                x.AddConsumer<RemoveImageRequestConsumer>();

                x.UsingAmazonSqs((context, configure) =>
                {
                    var awsSettings = ConfigurationHelper.GetAwsSettings(configuration);
                    if (!string.IsNullOrWhiteSpace(awsSettings.Region) &&
                        !string.IsNullOrWhiteSpace(awsSettings.AccessKey) &&
                        !string.IsNullOrWhiteSpace(awsSettings.SecretKey))
                    {
                        configure.Host(awsSettings.Region, h =>
                        {
                            h.AccessKey(awsSettings.AccessKey);
                            h.SecretKey(awsSettings.SecretKey);
                        });
                    }

                    configure.WaitTimeSeconds = 20;
                    var queueSettings = ConfigurationHelper.GetQueueSettings(configuration);
                    if (!string.IsNullOrWhiteSpace(queueSettings.RemoveImageRequest))
                    {
                        configure.ReceiveEndpoint(queueSettings.RemoveImageRequest, e =>
                        {
                            e.WaitTimeSeconds = 20;
                            e.DefaultContentType = new ContentType("application/json");
                            e.UseRawJsonDeserializer();
                            e.ConfigureConsumeTopology = false;
                            e.UseConsumerRetry(context);
                            e.ConfigureConsumer<RemoveImageRequestConsumer>(context);
                        });
                    }
                });
            }
            else
            {
                x.UsingInMemory();
                x.AddRider(rider =>
                {
                    rider.AddConsumer<RemoveImageRequestConsumer>();

                    rider.UsingKafka((context, k) =>
                    {
                        var kafkaSettings = ConfigurationHelper.GetKafkaSettings(configuration);
                        var topicSettings = ConfigurationHelper.GetTopicSettings(configuration);
                        k.Host(kafkaSettings.Url);
                        k.TopicEndpoint<byte[], RemoveImageRequest>(
                            topicSettings.RemoveImageRequest,
                            kafkaSettings.GroupId,
                            e =>
                            {
                                e.UseCommitPerMessage();
                                e.UseDeadLetterTopic(context, topicSettings.RemoveImageRequest);
                                e.UseConsumerRetry(context);
                                e.ConfigureConsumer<RemoveImageRequestConsumer>(context);
                                e.CreateIfMissing();
                            });
                    });
                });
            }
        });

        services.AddValidatedSettings<CachingSettings, CachingSettingsValidator>(configuration, CachingSettingsValidator.Section);
        services.AddFileStorageAgnosticServices(configuration);
        services.AddSignPackageServices(configuration);

        switch (configuration.GetValue<string>("Features:CachingMode"))
        {
            case "redis":
                services.AddRedisCache();
                services.AddScoped<IImageStorageCacheManager, ImageStorageRedisCacheService>();
                services.DecorateScoped<IImageStorageService, ImageStorageRedisCacheService>();
                break;
            default:
                services.AddMemoryCache();
                services.AddScoped<IImageStorageCacheManager, ImageStorageMemoryCacheService>();
                services.DecorateScoped<IImageStorageService, ImageStorageMemoryCacheService>();
                break;
        }

        return services;
    }
}

using LetsTalk.Server.Authentication.Client;
using LetsTalk.Server.Configuration;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Configuration.Validation;
using LetsTalk.Server.Cors;
using LetsTalk.Server.Email;
using LetsTalk.Server.Models.Kafka;
using LetsTalk.Server.Logging;
using LetsTalk.Server.Notifications.Abstractions;
using LetsTalk.Server.Notifications.GraphQL;
using LetsTalk.Server.Notifications.Handlers;
using LetsTalk.Server.Notifications.Services;
using MassTransit;
using System.Net.Mime;
using LetsTalk.Server.Messaging;

namespace LetsTalk.Server.Notifications;

public static class NotificationsServiceCollectionExtensions
{
    public static IServiceCollection AddNotificationsServices(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment = false)
    {
        services.AddSingleton<IConnectionManager, ConnectionManager>();
        services.AddSingleton<IOfflineMessageEmailer, OfflineMessageEmailer>();
        services.AddEmail(configuration, isDevelopment);
        services.Configure<ApplicationUrlSettings>(configuration.GetSection("ApplicationUrls"));
        services.AddNotificationChannel(configuration, isDevelopment);
        services.AddValidatedSettings<FeaturesSettings, FeaturesSettingsValidator>(configuration, FeaturesSettingsValidator.Section);
        services.AddAuthenticationClientServices(configuration);
        services.AddControllers();
        services.AddCredentialedCors(configuration);
        services.AddLoggingServices();
        services.AddAuthCookieSettings(configuration);
        services.AddConsumerRetrySettings(configuration);
        services.AddMassTransit(x =>
        {
            if (configuration.GetValue<string>("Features:EventBrokerMode") == "aws")
            {
                x.AddConsumer<NotificationConsumer>();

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
                    if (!string.IsNullOrWhiteSpace(queueSettings.Notification))
                    {
                        configure.ReceiveEndpoint(queueSettings.Notification, e =>
                        {
                            e.WaitTimeSeconds = 20;
                            e.DefaultContentType = new ContentType("application/json");
                            e.UseRawJsonDeserializer();
                            e.ConfigureConsumeTopology = false;
                            e.UseConsumerRetry(context);
                            e.ConfigureConsumer<NotificationConsumer>(context);
                        });
                    }
                });
            }
            else
            {
                x.UsingInMemory();
                x.AddRider(rider =>
                {
                    rider.AddConsumer<NotificationConsumer>();
                    rider.UsingKafka((context, k) =>
                    {
                        var kafkaSettings = ConfigurationHelper.GetKafkaSettings(configuration);
                        var topicSettings = ConfigurationHelper.GetTopicSettings(configuration);
                        k.Host(kafkaSettings.Url);
                        k.TopicEndpoint<Notification>(
                            topicSettings.Notification,
                            kafkaSettings.GroupId,
                            e =>
                            {
                                e.UseCommitPerMessage();
                                e.UseConsumerRetry(context);
                                e.ConfigureConsumer<NotificationConsumer>(context);
                                e.CreateIfMissing();
                            });
                    });
                });
            }
        });

        return services;
    }

    /// <summary>The way notifications reach clients: SignalR or the GraphQL subscription (spec 007, FR-005).</summary>
    public static IServiceCollection AddNotificationChannel(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment)
    {
        if (ApiModes.IsGraphQL(configuration))
        {
            return services.AddGraphQLSubscriptions(isDevelopment);
        }

        services.AddScoped<INotificationService, NotificationService>();
        services.AddSignalR(o => o.EnableDetailedErrors = isDevelopment);

        return services;
    }
}

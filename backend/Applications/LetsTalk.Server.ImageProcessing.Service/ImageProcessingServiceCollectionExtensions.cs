using LetsTalk.Server.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Configuration.Validation;
using LetsTalk.Server.FileStorage.AgnosticServices;
using LetsTalk.Server.ImageProcessing.Utility;
using MassTransit;
using LetsTalk.Server.Models.Kafka;
using System.Net.Mime;
using LetsTalk.Server.ImageProcessing.ImageResizeEngine;
using LetsTalk.Server.ImageProcessing.Utility.Abstractions;
using LetsTalk.Server.Resilience.Http;
using LetsTalk.Server.Messaging;

namespace LetsTalk.Server.ImageProcessing.Service;

public static class ImageProcessingServiceCollectionExtensions
{
    public static IServiceCollection AddImageProcessingServiceServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddFileStorageAgnosticServices(configuration);
        services.AddImageResizeEngineServices();
        services.AddConsumerRetrySettings(configuration);
        services.AddDeadLetterProducer(configuration);
        services.AddMassTransit(x =>
        {
            if (configuration.GetValue<string>("Features:EventBrokerMode") == "aws")
            {
                x.AddConsumer<ImageResizeRequestConsumer>();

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
                    if (!string.IsNullOrWhiteSpace(queueSettings.ImageResizeRequest))
                    {
                        configure.ReceiveEndpoint(queueSettings.ImageResizeRequest, e =>
                        {
                            e.WaitTimeSeconds = 20;
                            e.DefaultContentType = new ContentType("application/json");
                            e.UseRawJsonDeserializer();
                            e.ConfigureConsumeTopology = false;
                            e.UseConsumerRetry(context);
                            e.ConfigureConsumer<ImageResizeRequestConsumer>(context);
                        });
                    }
                });
            }
            else
            {
                x.UsingInMemory();
                x.AddRider(rider =>
                {
                    rider.AddConsumer<ImageResizeRequestConsumer>();
                    rider.UsingKafka((context, k) =>
                    {
                        var kafkaSettings = ConfigurationHelper.GetKafkaSettings(configuration);
                        var topicSettings = ConfigurationHelper.GetTopicSettings(configuration);
                        k.Host(kafkaSettings.Url);
                        k.TopicEndpoint<byte[], ImageResizeRequest>(
                            topicSettings.ImageResizeRequest,
                            kafkaSettings.GroupId,
                            e =>
                            {
                                e.UseCommitPerMessage();
                                e.UseDeadLetterTopic(context, topicSettings.ImageResizeRequest);
                                e.UseConsumerRetry(context);
                                e.ConfigureConsumer<ImageResizeRequestConsumer>(context);
                                e.CreateIfMissing();
                            });
                    });
                });
            }
        });

        services.AddFileStorageSettings(configuration, requireBasePath: true);
        services.Configure<ApplicationUrlSettings>(configuration.GetSection("ApplicationUrls"));
        services.AddHttpRetrySettings(configuration);
        services.AddHttpClient(nameof(ImageResizeRequestConsumer)).AddHttpRetry(nameof(ImageResizeRequestConsumer));
        services.AddScoped<IImageProcessingService, ImageProcessingService>();

        return services;
    }
}

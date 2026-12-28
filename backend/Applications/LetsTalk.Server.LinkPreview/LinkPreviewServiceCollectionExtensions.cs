using LetsTalk.Server.Configuration;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.LinkPreview.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using LetsTalk.Server.LinkPreview.Utility.Abstractions;
using LetsTalk.Server.LinkPreview.Utility.Services;
using MassTransit;
using LetsTalk.Server.Models.Kafka;
using System.Net.Mime;
using LetsTalk.Server.DependencyInjection;
using LetsTalk.Server.Resilience.Http;
using LetsTalk.Server.Messaging;

namespace LetsTalk.Server.LinkPreview;

public static class LinkPreviewServiceCollectionExtensions
{
    public static IServiceCollection AddLinkPreviewServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddConsumerRetrySettings(configuration);
        services.AddDeadLetterProducer(configuration);
        services.AddMassTransit(x =>
        {
            if (configuration.GetValue<string>("Features:EventBrokerMode") == "aws")
            {
                x.AddConsumer<LinkPreviewRequestConsumer>();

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
                    configure.ReceiveEndpoint("letstalk-link-preview-request-queue", e =>
                    {
                        e.WaitTimeSeconds = 20;
                        e.DefaultContentType = new ContentType("application/json");
                        e.UseRawJsonDeserializer();
                        e.ConfigureConsumeTopology = false;
                        e.UseConsumerRetry(context);
                        e.ConfigureConsumer<LinkPreviewRequestConsumer>(context);
                    });
                });
            }
            else
            {
                x.UsingInMemory();

                x.AddRider(rider =>
                {
                    rider.AddConsumer<LinkPreviewRequestConsumer>();
                    rider.UsingKafka((context, k) =>
                    {
                        var kafkaSettings = ConfigurationHelper.GetKafkaSettings(configuration);
						var topicSettings = ConfigurationHelper.GetTopicSettings(configuration);
                        k.Host(kafkaSettings.Url);
                        k.TopicEndpoint<byte[], LinkPreviewRequest>(
                            topicSettings.LinkPreviewRequest,
                            kafkaSettings.GroupId,
                            e =>
                            {
                                e.UseCommitPerMessage();
                                e.UseDeadLetterTopic(context, topicSettings.LinkPreviewRequest);
                                e.UseConsumerRetry(context);
                                e.ConfigureConsumer<LinkPreviewRequestConsumer>(context);
                                e.CreateIfMissing();
                            });
                    });
                });
            }
        });
        services.Configure<ApplicationUrlSettings>(configuration.GetSection("ApplicationUrls"));
        services.Configure<LinkPreviewSettings>(configuration.GetSection("LinkPreview"));
        services.AddScoped<IHttpClientService, HttpClientService>();
        services.AddHttpRetrySettings(configuration);
        // Retry policy is applied for downloading the content of the link preview request
        // and for the API client used by the link preview service
        services.AddHttpClient(nameof(HttpClientService)).AddHttpRetry(nameof(HttpClientService));
        services.AddHttpClient(LinkPreviewRequestConsumer.ApiClientName).AddHttpRetry(LinkPreviewRequestConsumer.ApiClientName);
        services.AddScoped<IDownloadService, DownloadService>();
        services.AddScoped<IRegexService, RegexService>();
        services.AddScoped<ILinkPreviewService, FallbackLinkPreviewService>();
        services.DecorateScoped<ILinkPreviewService, LinkPreviewService>();
        services.AddScoped<ILinkPreviewLogger, LinkPreviewLogger>();

        return services;
    }
}

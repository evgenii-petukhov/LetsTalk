using System.Net;
using FluentAssertions;
using HotChocolate.Execution;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Notifications.Abstractions;
using LetsTalk.Server.Notifications.GraphQL;
using LetsTalk.Server.Notifications.Services;
using LetsTalk.Server.Notifications.Tests.GraphQL;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.Notifications.Tests;

[TestFixture]
public class NotificationsModeTests
{
    private const string ApiModeKey = "Features:ApiMode";
    private const string Negotiate = "/notifications/negotiate?negotiateVersion=1";

    [TestCase(null, typeof(NotificationService), false)]
    [TestCase("rest", typeof(NotificationService), false)]
    [TestCase("graphql", typeof(GraphQLNotificationService), true)]
    [TestCase("GraphQL", typeof(GraphQLNotificationService), true)]
    public void AddNotificationsServices_ShouldRegisterTheChannelOfTheMode(string? mode, Type channel, bool graphql)
    {
        var services = AddNotificationsServices(mode);

        services.Should().ContainSingle(x => x.ServiceType == typeof(INotificationService))
            .Which.ImplementationType.Should().Be(channel);
        services.Any(x => x.ServiceType == typeof(IRequestExecutorProvider)).Should().Be(graphql);
        services.Any(x => x.ServiceType == typeof(IHubContext<>)).Should().Be(!graphql);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task AddNotificationChannel_WhenRestMode_ShouldSendDetailedHubErrorsOnlyInDevelopment(bool isDevelopment)
    {
        var services = new ServiceCollection();
        services.AddNotificationChannel(new ConfigurationBuilder().Build(), isDevelopment);
        await using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<HubOptions>>().Value;

        options.EnableDetailedErrors.Should().Be(isDevelopment);
    }

    [Test]
    public async Task AddNotificationsServices_WhenTheModeIsUnknown_ShouldFailTheSettingsCheck()
    {
        var services = AddNotificationsServices("both");
        await using var provider = services.BuildServiceProvider();

        var act = () => provider.GetRequiredService<IOptions<FeaturesSettings>>().Value;

        act.Should().Throw<OptionsValidationException>().WithMessage($"*{ApiModeKey}*both*");
    }

    [Test]
    public async Task Endpoint_WhenRestMode_ShouldBeTheSignalRHub()
    {
        await using var host = await NotificationsTestHost.StartAsync(apiMode: "rest");
        using var client = host.Server.CreateClient();

        using var response = await client.PostAsync(Negotiate, null);
        using var socket = await GraphQLSocket.OpenAsync(host);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        // The hub takes the socket and waits for its own handshake, so a GraphQL client is never acknowledged
        var initialize = socket.InitializeAsync(NotificationsTestHost.TokenA);
        var finished = await Task.WhenAny(initialize, Task.Delay(TimeSpan.FromSeconds(2)));
        var acknowledged = finished == initialize && await initialize;
        acknowledged.Should().BeFalse();
    }

    [Test]
    public async Task Endpoint_WhenGraphQLMode_ShouldNotServeSignalRNorHttpRequests()
    {
        await using var host = await NotificationsTestHost.StartAsync();
        using var client = host.Server.CreateClient();

        using var negotiate = await client.PostAsync(Negotiate, null);
        using var post = await client.PostAsync("/notifications", new StringContent("{\"query\":\"{ version }\"}"));
        using var get = await client.GetAsync("/notifications?query=%7Bversion%7D");

        negotiate.IsSuccessStatusCode.Should().BeFalse();
        post.IsSuccessStatusCode.Should().BeFalse();
        get.IsSuccessStatusCode.Should().BeFalse();
    }

    [TestCase("rest")]
    [TestCase("graphql")]
    public async Task Endpoint_WhenAskedAtTheOldAddress_ShouldNotBeServed(string mode)
    {
        await using var host = await NotificationsTestHost.StartAsync(apiMode: mode);
        using var client = host.Server.CreateClient();

        using var response = await client.PostAsync("/messagehub/negotiate?negotiateVersion=1", null);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static IServiceCollection AddNotificationsServices(string? mode)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [ApiModeKey] = mode,
                ["Kafka:Url"] = "127.0.0.1:9092",
                ["Kafka:GroupId"] = "test",
                ["Topics:Notification"] = "test-notification-topic"
            })
            .Build();
        var services = new ServiceCollection();

        services.AddNotificationsServices(configuration);

        return services;
    }
}

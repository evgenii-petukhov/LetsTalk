using System.Text.Json;
using FluentAssertions;
using LetsTalk.Server.Models.Dtos;
using LetsTalk.Server.Models.Kafka;
using LetsTalk.Server.Notifications.Handlers;
using LetsTalk.Server.Notifications.Abstractions;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace LetsTalk.Server.Notifications.Tests.GraphQL;

[TestFixture]
public class SubscriptionTests
{
    private const string ProbeId = "probe";
    private const string ReadyId = "ready";
    private const long Created = 1_796_000_000_000;

    private NotificationsTestHost _host = null!;

    [SetUp]
    public async Task SetUp() => _host = await NotificationsTestHost.StartAsync();

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task Consume_WhenANotificationCarriesAllFivePayloads_ShouldDeliverEachInOrder()
    {
        // Arrange
        using var socket = await ListenAsync(NotificationsTestHost.TokenA, NotificationsTestHost.AccountA);
        var context = new Mock<ConsumeContext<Notification>>();
        context.SetupGet(x => x.Message).Returns(new Notification
        {
            RecipientId = NotificationsTestHost.AccountA,
            Message = new MessageDto { Id = "m", Created = Created, IsMine = false },
            LinkPreview = new LinkPreviewDto { MessageId = "m", Url = "https://example.com" },
            ImagePreview = new ImagePreviewDto { MessageId = "m", Id = "i", Width = 1, Height = 2 },
            IncomingCall = new IncomingCallRequest { CallId = "c", Offer = "offer", ChatId = "chat" },
            EstablishConnection = new EstablishConnectionRequest { CallId = "c", Answer = "answer", ChatId = "chat" }
        });
        await using var scope = _host.Services.CreateAsyncScope();
        var consumer = new NotificationConsumer(
            scope.ServiceProvider.GetRequiredService<INotificationService>(),
            Mock.Of<IOfflineMessageEmailer>());

        // Act
        await consumer.Consume(context.Object);
        var received = new List<JsonElement>();
        for (var i = 0; i < 5; i++)
        {
            received.Add(await socket.ReceiveNotificationAsync());
        }

        // Assert
        received.Select(x => x.GetProperty("__typename").GetString()).Should()
            .Equal("Message", "LinkPreview", "ImagePreview", "IncomingCall", "EstablishConnection");
        received[0].GetProperty("created").GetInt64().Should().Be(Created);
        received[1].GetProperty("url").GetString().Should().Be("https://example.com");
        received[2].GetProperty("height").GetInt32().Should().Be(2);
        received[3].GetProperty("offer").GetString().Should().Be("offer");
        received[4].GetProperty("answer").GetString().Should().Be("answer");
    }

    [Test]
    public async Task Notify_WhenAnotherAccountIsNotified_ShouldDeliverOnlyOwnNotifications()
    {
        // Arrange
        using var socketA = await ListenAsync(NotificationsTestHost.TokenA, NotificationsTestHost.AccountA);
        using var socketB = await ListenAsync(NotificationsTestHost.TokenB, NotificationsTestHost.AccountB);

        // Act
        await NotifyAsync(NotificationsTestHost.AccountB, "for-b");
        await NotifyAsync(NotificationsTestHost.AccountA, "for-a");

        // Assert
        (await ReceiveIdAsync(socketA)).Should().Be("for-a");
        (await ReceiveIdAsync(socketB)).Should().Be("for-b");
    }

    [Test]
    public async Task Notify_WhenOneAccountHasTwoConnections_ShouldDeliverToBoth()
    {
        // Arrange
        using var first = await ListenAsync(NotificationsTestHost.TokenA, NotificationsTestHost.AccountA);
        using var second = await ListenAsync(NotificationsTestHost.TokenA, NotificationsTestHost.AccountA);
        await DrainAsync(first, NotificationsTestHost.AccountA);

        // Act
        await NotifyAsync(NotificationsTestHost.AccountA, "m");

        // Assert
        (await ReceiveUntilAsync(first, "m")).Should().BeTrue();
        (await ReceiveUntilAsync(second, "m")).Should().BeTrue();
    }

    [Test]
    public async Task Notify_WhenABurstExceedsTheLibraryDefaultBuffer_ShouldDeliverAll()
    {
        // Arrange: spec 007, FR-004; the library keeps 64 by default
        const int burst = 1000;
        using var socket = await ListenAsync(NotificationsTestHost.TokenA, NotificationsTestHost.AccountA);

        // Act
        for (var i = 0; i < burst; i++)
        {
            await NotifyAsync(NotificationsTestHost.AccountA, $"{i}");
        }

        var ids = new List<string?>();
        for (var i = 0; i < burst; i++)
        {
            ids.Add(await ReceiveIdAsync(socket));
        }

        // Assert
        ids.Should().Equal(Enumerable.Range(0, burst).Select(i => $"{i}"));
    }

    [Test]
    public async Task Notify_WhenASubscriberDoesNotRead_ShouldNotBlock()
    {
        // Arrange
        using var socket = await ListenAsync(NotificationsTestHost.TokenA, NotificationsTestHost.AccountA);

        // Act
        var act = async () =>
        {
            for (var i = 0; i < 10_000; i++)
            {
                await NotifyAsync(NotificationsTestHost.AccountA, $"{i}");
            }
        };

        // Assert: one stalled client must not stop the consumer that serves everybody
        await act.Should().CompleteWithinAsync(TimeSpan.FromSeconds(10));
    }

    [Test]
    public async Task Subscribe_WhenAClientNamesAnAccount_ShouldBeRefused()
    {
        // Arrange
        using var socket = await GraphQLSocket.OpenAsync(_host);
        await socket.InitializeAsync(NotificationsTestHost.TokenA);

        // Act
        await socket.SubscribeAsync(
            $"subscription {{ notifications(accountId: \"{NotificationsTestHost.AccountB}\") {{ __typename }} }}");

        // Assert
        (await socket.ReceiveAsync())!.Value.GetProperty("type").GetString().Should().Be("error");
    }

    private async Task<GraphQLSocket> ListenAsync(string token, string accountId)
    {
        var socket = await GraphQLSocket.OpenAsync(_host);
        (await socket.InitializeAsync(token)).Should().BeTrue();
        await socket.SubscribeAsync();
        await WaitUntilSubscribedAsync(socket, accountId);
        return socket;
    }

    // The protocol does not acknowledge a subscription, so probes are sent until one arrives
    private async Task WaitUntilSubscribedAsync(GraphQLSocket socket, string accountId)
    {
        var received = socket.ReceiveNotificationAsync();
        while (!received.IsCompleted)
        {
            await NotifyAsync(accountId, ProbeId);
            await Task.WhenAny(received, Task.Delay(50));
        }

        await received;
        await DrainAsync(socket, accountId);
    }

    private async Task DrainAsync(GraphQLSocket socket, string accountId)
    {
        await NotifyAsync(accountId, ReadyId);
        (await ReceiveUntilAsync(socket, ReadyId)).Should().BeTrue();
    }

    private static async Task<bool> ReceiveUntilAsync(GraphQLSocket socket, string id)
    {
        while (await ReceiveIdAsync(socket) != id)
        {
        }

        return true;
    }

    private static async Task<string?> ReceiveIdAsync(GraphQLSocket socket) =>
        (await socket.ReceiveNotificationAsync()).GetProperty("id").GetString();

    private Task NotifyAsync(string accountId, string id) => _host.NotifyAsync(accountId, new MessageDto { Id = id });
}

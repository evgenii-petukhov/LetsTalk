using FluentAssertions;
using LetsTalk.Server.Notifications.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace LetsTalk.Server.Notifications.Tests.GraphQL;

/// <summary>
/// An accepted GraphQL socket counts as a connection of its account, as a SignalR connection does, so that the
/// service can tell whether a recipient is connected in either mode (spec 011, FR-001 and US3).
/// </summary>
[TestFixture]
public class SocketPresenceTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private NotificationsTestHost _host = null!;
    private IConnectionManager _connections = null!;

    [SetUp]
    public async Task SetUp()
    {
        _host = await NotificationsTestHost.StartAsync();
        _connections = _host.Services.GetRequiredService<IConnectionManager>();
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task Connect_WhenTheSocketIsAccepted_ShouldRegisterItForTheAccount()
    {
        // Act
        using var socket = await GraphQLSocket.OpenAsync(_host);
        await socket.InitializeAsync(NotificationsTestHost.TokenA);

        // Assert
        _connections.GetConnectionIds(NotificationsTestHost.AccountA).Should().HaveCount(1);
        _connections.GetConnectionIds(NotificationsTestHost.AccountB).Should().BeEmpty();
    }

    [Test]
    public async Task Connect_WhenTheAccountOpensTwoSockets_ShouldRegisterBoth()
    {
        // Act
        using var first = await GraphQLSocket.OpenAsync(_host);
        await first.InitializeAsync(NotificationsTestHost.TokenA);
        using var second = await GraphQLSocket.OpenAsync(_host, NotificationsTestHost.TokenA, NotificationsTestHost.AllowedOrigin);
        await second.InitializeAsync();

        // Assert
        _connections.GetConnectionIds(NotificationsTestHost.AccountA).Should().HaveCount(2);
    }

    [Test]
    public async Task Close_WhenTheSocketIsClosed_ShouldRemoveItAndKeepTheOthers()
    {
        // Arrange
        using var staying = await GraphQLSocket.OpenAsync(_host);
        await staying.InitializeAsync(NotificationsTestHost.TokenA);
        using var leaving = await GraphQLSocket.OpenAsync(_host);
        await leaving.InitializeAsync(NotificationsTestHost.TokenA);

        // Act
        await leaving.CloseAsync();

        // Assert
        await WaitUntilAsync(() => _connections.GetConnectionIds(NotificationsTestHost.AccountA).Count == 1);
        _connections.GetConnectionIds(NotificationsTestHost.AccountA).Should().HaveCount(1);
    }

    [Test]
    public async Task Close_WhenTheLastSocketIsClosed_ShouldLeaveTheAccountWithoutConnections()
    {
        // Arrange
        using var socket = await GraphQLSocket.OpenAsync(_host);
        await socket.InitializeAsync(NotificationsTestHost.TokenA);

        // Act
        await socket.CloseAsync();

        // Assert
        await WaitUntilAsync(() => _connections.GetConnectionIds(NotificationsTestHost.AccountA).Count == 0);
        _connections.GetConnectionIds(NotificationsTestHost.AccountA).Should().BeEmpty();
    }

    [TestCase("unknown")]
    [TestCase(NotificationsTestHost.UnavailableToken)]
    public async Task Connect_WhenTheSocketIsRejected_ShouldRegisterNothing(string token)
    {
        // Act
        using var socket = await GraphQLSocket.OpenAsync(_host);
        var accepted = await socket.InitializeAsync(token);
        await socket.CloseAsync();

        // Assert
        accepted.Should().BeFalse();
        _connections.GetConnectionIds(NotificationsTestHost.AccountA).Should().BeEmpty();
        _connections.GetConnectionIds(NotificationsTestHost.AccountB).Should().BeEmpty();
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Patience;
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }
    }
}

using FluentAssertions;
using Microsoft.Extensions.Hosting;

namespace LetsTalk.Server.Notifications.Tests.GraphQL;

[TestFixture]
public class SocketAuthenticationTests
{
    private const string ForeignOrigin = "https://evil.example";
    private const string UnknownToken = "unknown";
    private const string IntrospectionQuery = "{ __schema { queryType { name } } }";

    private NotificationsTestHost _host = null!;

    [SetUp]
    public async Task SetUp() => _host = await NotificationsTestHost.StartAsync();

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task Connect_WhenCookieAndAllowedOrigin_ShouldAccept()
    {
        using var socket = await GraphQLSocket.OpenAsync(_host, NotificationsTestHost.TokenA, NotificationsTestHost.AllowedOrigin);

        (await socket.InitializeAsync()).Should().BeTrue();
    }

    [TestCase(ForeignOrigin)]
    [TestCase(null)]
    public async Task Connect_WhenCookieAndNotAnAllowedOrigin_ShouldReject(string? origin)
    {
        using var socket = await GraphQLSocket.OpenAsync(_host, NotificationsTestHost.TokenA, origin);

        // Also with a valid token in the payload: the cookie says this is a browser
        (await socket.InitializeAsync(NotificationsTestHost.TokenA)).Should().BeFalse();
    }

    [Test]
    public async Task Connect_WhenTheCookieTokenIsInvalid_ShouldReject()
    {
        using var socket = await GraphQLSocket.OpenAsync(_host, UnknownToken, NotificationsTestHost.AllowedOrigin);

        (await socket.InitializeAsync()).Should().BeFalse();
    }

    [Test]
    public async Task Connect_WhenThePayloadCarriesAValidToken_ShouldAccept()
    {
        using var socket = await GraphQLSocket.OpenAsync(_host);

        (await socket.InitializeAsync(NotificationsTestHost.TokenA)).Should().BeTrue();
    }

    [TestCase(UnknownToken)]
    [TestCase("")]
    [TestCase(null)]
    public async Task Connect_WhenThereIsNoValidCredential_ShouldReject(string? token)
    {
        using var socket = await GraphQLSocket.OpenAsync(_host);

        (await socket.InitializeAsync(token)).Should().BeFalse();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Connect_WhenTheAuthenticationServiceIsUnavailable_ShouldReject(bool cookie)
    {
        using var socket = await GraphQLSocket.OpenAsync(
            _host,
            cookie ? NotificationsTestHost.UnavailableToken : null,
            NotificationsTestHost.AllowedOrigin);

        (await socket.InitializeAsync(cookie ? null : NotificationsTestHost.UnavailableToken)).Should().BeFalse();
    }

    [Test]
    public async Task Introspection_WhenOutsideDevelopment_ShouldBeRefused()
    {
        using var socket = await GraphQLSocket.OpenAsync(_host);
        await socket.InitializeAsync(NotificationsTestHost.TokenA);

        await socket.SubscribeAsync(IntrospectionQuery);

        (await socket.ReceiveAsync())!.Value.GetRawText().Should().Contain("\"type\":\"error\"").And.NotContain("\"queryType\":");
    }

    [Test]
    public async Task Introspection_WhenInDevelopment_ShouldAnswer()
    {
        await using var host = await NotificationsTestHost.StartAsync(Environments.Development);
        using var socket = await GraphQLSocket.OpenAsync(host);
        await socket.InitializeAsync(NotificationsTestHost.TokenA);

        await socket.SubscribeAsync(IntrospectionQuery);

        (await socket.ReceiveAsync())!.Value.GetRawText().Should().Contain("\"queryType\":");
    }
}

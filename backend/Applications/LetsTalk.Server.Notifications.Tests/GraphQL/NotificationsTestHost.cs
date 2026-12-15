using LetsTalk.Server.Authentication.Client.Abstractions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Cors;
using LetsTalk.Server.Notifications.Abstractions;
using LetsTalk.Server.Notifications.GraphQL;
using LetsTalk.Server.Notifications.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Grpc.Core;

namespace LetsTalk.Server.Notifications.Tests.GraphQL;

/// <summary>
/// The notifications endpoint of either mode on an in-memory server, with a mocked Authentication service
/// and without the event broker.
/// </summary>
internal sealed class NotificationsTestHost : IAsyncDisposable
{
    public const string AllowedOrigin = "https://app.example.com";
    public const string AccountA = "account-a";
    public const string AccountB = "account-b";
    public const string TokenA = "token-a";
    public const string TokenB = "token-b";
    public const string UnavailableToken = "token-unavailable";

    private readonly WebApplication _app;

    private NotificationsTestHost(WebApplication app) => _app = app;

    public TestServer Server => _app.GetTestServer();

    public static async Task<NotificationsTestHost> StartAsync(string? environment = null, string apiMode = "graphql")
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environment ?? Environments.Production
        });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Features:ApiMode"] = apiMode,
            ["Cors:AllowedOrigins:0"] = AllowedOrigin
        });

        var authenticationClient = new Mock<IAuthenticationClient>();
        authenticationClient.Setup(x => x.ValidateJwtTokenAsync(TokenA)).ReturnsAsync(AccountA);
        authenticationClient.Setup(x => x.ValidateJwtTokenAsync(TokenB)).ReturnsAsync(AccountB);
        authenticationClient.Setup(x => x.ValidateJwtTokenAsync(UnavailableToken))
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "down")));

        builder.Services.AddSingleton(authenticationClient.Object);
        builder.Services.AddCredentialedCors(builder.Configuration);
        builder.Services.Configure<AuthCookieSettings>(_ => { });
        builder.Services.AddSingleton<IConnectionManager, ConnectionManager>();
        builder.Services.AddNotificationChannel(builder.Configuration, builder.Environment.IsDevelopment());

        var app = builder.Build();
        app.MapNotificationsEndpoint();
        await app.StartAsync();

        return new NotificationsTestHost(app);
    }

    /// <summary>Delivers a notification the way the broker consumer does.</summary>
    public async Task NotifyAsync<T>(string accountId, T payload)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<INotificationService>()
            .SendNotificationAsync(accountId, payload, typeof(T).Name);
    }

    public IServiceProvider Services => _app.Services;

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}

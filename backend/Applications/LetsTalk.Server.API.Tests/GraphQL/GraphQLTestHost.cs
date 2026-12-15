using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using LetsTalk.Server.API.Controllers;
using LetsTalk.Server.API.Core.MappingProfiles;
using LetsTalk.Server.API.GraphQL;
using LetsTalk.Server.API.Middleware;
using LetsTalk.Server.API.Operations;
using LetsTalk.Server.Authentication.Client.Abstractions;
using LetsTalk.Server.Authentication.Contracts;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Cors;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using LetsTalk.Server.SignPackage.Abstractions;
using LetsTalk.Server.SignPackage.Models;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace LetsTalk.Server.API.Tests.GraphQL;

/// <summary>
/// The GraphQL endpoint behind the same middleware as in the API, on an in-memory server, with a mocked
/// mediator and Authentication service.
/// </summary>
internal sealed class GraphQLTestHost : IAsyncDisposable
{
    public const string Path = "/graphql";
    public const string AccountId = "account-1";
    public const string Token = "valid-token";
    public const string AllowedOrigin = "https://app.example.com";
    public const int MessagesPerPage = 7;
    public const string ValidSignature = "valid-signature";

    /// <summary>A valid token of the same account, issued for a background process (spec 008).</summary>
    public static readonly string BackgroundToken = new JwtSecurityTokenHandler().WriteToken(
        new JwtSecurityToken(claims: [new Claim(TokenUse.Claim, TokenUse.Background)]));

    private readonly WebApplication _app;

    private GraphQLTestHost(WebApplication app, Mock<IMediator> mediator)
    {
        _app = app;
        Mediator = mediator;
        Client = app.GetTestClient();
    }

    public Mock<IMediator> Mediator { get; }

    public HttpClient Client { get; }

    public IServiceProvider Services => _app.Services;

    /// <param name="configureServices">Replaces registrations after the defaults, for example an operation.</param>
    public static async Task<GraphQLTestHost> StartAsync(
        string? environment = null,
        string? apiMode = "graphql",
        Action<IServiceCollection>? configureServices = null)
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

        var mediator = new Mock<IMediator>();
        var authenticationClient = new Mock<IAuthenticationClient>();
        authenticationClient.Setup(x => x.ValidateJwtTokenAsync(Token)).ReturnsAsync(AccountId);
        authenticationClient.Setup(x => x.ValidateJwtTokenAsync(BackgroundToken)).ReturnsAsync(AccountId);

        builder.Services.AddSingleton(mediator.Object);
        builder.Services.AddSingleton(authenticationClient.Object);
        builder.Services.AddSingleton(Mock.Of<IAccountIdFormat>(x => x.IsValid(It.IsAny<string>())));
        var signPackageService = new Mock<ISignPackageService>();
        signPackageService
            .Setup(x => x.Validate(It.IsAny<ISignable>()))
            .Returns((ISignable signable) => signable.Signature == ValidSignature);
        builder.Services.AddSingleton(signPackageService.Object);
        // The real operations, so these tests also check that GraphQL sends the commands REST sends
        builder.Services.AddApiOperations();
        builder.Services.AddAutoMapper(_ => { }, typeof(MessageProfile).Assembly);
        builder.Services.AddControllers().AddApplicationPart(typeof(ApiController).Assembly);
        builder.Services.AddCredentialedCors(builder.Configuration);
        builder.Services.Configure<AuthCookieSettings>(_ => { });
        builder.Services.Configure<MessagingSettings>(x => x.MessagesPerPage = MessagesPerPage);
        builder.Services.AddGraphQLApi(builder.Configuration, builder.Environment.IsDevelopment());
        configureServices?.Invoke(builder.Services);

        var app = builder.Build();
        app.UseCustomExceptionHandling();
        app.UseRouting();
        app.UseJwtMiddleware();
        app.MapControllers();
        app.MapGraphQLApi();
        await app.StartAsync();

        return new GraphQLTestHost(app, mediator);
    }

    /// <summary>Posts one operation with a valid token in the header.</summary>
    public Task<GraphQLResponse> ExecuteAsync(string query) => ExecuteAsync(query, request =>
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token));

    public Task<GraphQLResponse> ExecuteAsync(string query, Action<HttpRequestMessage> configure) =>
        PostAsync(new { query }, configure);

    /// <summary>Posts one operation and its variables with a valid token in the header.</summary>
    public Task<GraphQLResponse> ExecuteAsync(string query, object variables) =>
        PostAsync(new { query, variables }, request =>
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token));

    private async Task<GraphQLResponse> PostAsync(object payload, Action<HttpRequestMessage> configure)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Path) { Content = JsonContent.Create(payload) };
        configure(request);
        using var response = await Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        return new GraphQLResponse((int)response.StatusCode, body);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}

internal sealed record GraphQLResponse(int StatusCode, string Body)
{
    public JsonElement Json => JsonDocument.Parse(Body).RootElement;

    public JsonElement Data => Json.GetProperty("data");

    public bool HasErrors => Json.TryGetProperty("errors", out _);

    public JsonElement FirstError => Json.GetProperty("errors")[0];

    public string? ErrorCode => FirstError.GetProperty("extensions").GetProperty("code").GetString();
}

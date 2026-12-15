using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using FluentAssertions;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Tests.GraphQL;
using LetsTalk.Server.Authentication.Client.Abstractions;
using LetsTalk.Server.Authentication.Contracts;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace LetsTalk.Server.API.Tests;

/// <summary>The two preview reports accept a background token only, in both communication modes (spec 008, FR-004).</summary>
[TestFixture]
public class PreviewReportAccessTests
{
    private const string LinkRoute = "/api/Message/SetLinkPreview";
    private const string PictureRoute = "/api/Message/SetImagePreview";
    private const string Sender = "sender-1";
    private const string CookieName = "auth-token";

    private static IEnumerable<TestCaseData> RoutesAndModes() =>
        from route in new[] { LinkRoute, PictureRoute }
        from mode in new[] { "rest", "graphql" }
        select new TestCaseData(route, mode);

    [TestCaseSource(nameof(RoutesAndModes))]
    public async Task PreviewReport_WhenCredentialIsBackground_ShouldSendTheCommandForItsAccount(string route, string mode)
    {
        // Arrange
        var token = CreateJwt(TokenUse.Background);
        await using var host = await StartAsync(mode, token);

        // Act
        var status = await PatchAsync(host, route, request =>
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token));

        // Assert
        status.Should().Be(HttpStatusCode.OK);
        host.Mediator.Invocations.Select(invocation => invocation.Arguments[0]).Should().ContainSingle()
            .Which.Should().Match(command =>
                (command as SetLinkPreviewCommand) != null && ((SetLinkPreviewCommand)command).AccountId == Sender
                || (command as SetImagePreviewCommand) != null && ((SetImagePreviewCommand)command).AccountId == Sender);
    }

    [TestCaseSource(nameof(RoutesAndModes))]
    public async Task PreviewReport_WhenCredentialIsAnAccessTokenInTheHeader_ShouldAnswerForbidden(string route, string mode)
    {
        // Arrange
        var token = CreateJwt(use: null);
        await using var host = await StartAsync(mode, token);

        // Act
        var status = await PatchAsync(host, route, request =>
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token));

        // Assert
        status.Should().Be(HttpStatusCode.Forbidden);
        host.Mediator.Invocations.Should().BeEmpty();
    }

    [TestCaseSource(nameof(RoutesAndModes))]
    public async Task PreviewReport_WhenCredentialIsTheSessionCookie_ShouldAnswerForbidden(string route, string mode)
    {
        // Arrange: the web app's own origin, so the origin check lets the request through
        var token = CreateJwt(use: null);
        await using var host = await StartAsync(mode, token);

        // Act
        var status = await PatchAsync(host, route, request =>
        {
            request.Headers.Add("Cookie", $"{CookieName}={token}");
            request.Headers.Add("Origin", GraphQLTestHost.AllowedOrigin);
        });

        // Assert
        status.Should().Be(HttpStatusCode.Forbidden);
        host.Mediator.Invocations.Should().BeEmpty();
    }

    [TestCase(LinkRoute)]
    [TestCase(PictureRoute)]
    public async Task PreviewReport_WhenNotSignedIn_ShouldAnswerUnauthorized(string route)
    {
        // Arrange
        await using var host = await StartAsync("rest", CreateJwt(TokenUse.Background));

        // Act
        var status = await PatchAsync(host, route, _ => { });

        // Assert
        status.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static Task<GraphQLTestHost> StartAsync(string mode, string validToken)
    {
        var authenticationClient = new Mock<IAuthenticationClient>();
        authenticationClient.Setup(x => x.ValidateJwtTokenAsync(validToken)).ReturnsAsync(Sender);
        return GraphQLTestHost.StartAsync(
            apiMode: mode,
            configureServices: services => services.AddSingleton(authenticationClient.Object));
    }

    private static async Task<HttpStatusCode> PatchAsync(
        GraphQLTestHost host,
        string route,
        Action<HttpRequestMessage> configure)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, route)
        {
            Content = JsonContent.Create(new { messageId = "message-1", chatId = "chat-1" })
        };
        configure(request);
        using var response = await host.Client.SendAsync(request);
        return response.StatusCode;
    }

    private static string CreateJwt(string? use) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            claims: use is null ? [] : [new Claim(TokenUse.Claim, use)]));
}

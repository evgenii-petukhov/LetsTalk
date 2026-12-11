using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using LetsTalk.Server.API.Core.Features.Account.Queries.GetAccounts;
using LetsTalk.Server.API.Middleware.Exceptions;
using LetsTalk.Server.Exceptions;
using LetsTalk.Server.Models.Dtos;
using FluentValidation.Results;
using MediatR;
using Microsoft.Extensions.Hosting;
using Moq;

namespace LetsTalk.Server.API.Tests.GraphQL;

[TestFixture]
public class GraphQLSecurityTests
{
    private const string AccountsQuery = "{ accounts { id } }";
    private const string IntrospectionQuery = "{ __schema { queryType { name } } }";
    private const string DeepQuery =
        "{ __schema { types { fields { type { ofType { ofType { ofType { name } } } } } } } }";
    private const string InternalDetail = "the database password is wrong";
    private const string ForeignOrigin = "https://evil.example";
    private const string CookieHeader = "auth-token=" + GraphQLTestHost.Token;

    [Test]
    public async Task Execute_WhenNotSignedIn_ShouldAnswerUnauthenticatedAndSendNothing()
    {
        await using var host = await GraphQLTestHost.StartAsync();

        var response = await host.ExecuteAsync(AccountsQuery, _ => { });

        response.ErrorCode.Should().Be("UNAUTHENTICATED");
        host.Mediator.Invocations.Should().BeEmpty();
    }

    [Test]
    public async Task Execute_WhenTheCookieIsNoLongerValid_ShouldAnswerUnauthenticatedAndSendNothing()
    {
        await using var host = await GraphQLTestHost.StartAsync();

        var response = await host.ExecuteAsync(AccountsQuery, request => request.Headers.Add("Cookie", "auth-token=expired"));

        response.ErrorCode.Should().Be("UNAUTHENTICATED");
        host.Mediator.Invocations.Should().BeEmpty();
    }

    private static IEnumerable<TestCaseData> Exceptions()
    {
        yield return new TestCaseData(new BadRequestException("Invalid request"), "BAD_REQUEST");
        yield return new TestCaseData(new NotFoundException("Chat was not found."), "NOT_FOUND");
        yield return new TestCaseData(new ServiceUnavailableException("Not available", null), "SERVICE_UNAVAILABLE");
        yield return new TestCaseData(new UnauthorizedAccessException("Invalid token"), "UNAUTHENTICATED");
        yield return new TestCaseData(new InvalidOperationException(InternalDetail), "INTERNAL");
    }

    [TestCaseSource(nameof(Exceptions))]
    public async Task Execute_WhenAResolverThrows_ShouldAnswerWithTheCodeOfTheException(Exception exception, string code)
    {
        await using var host = await GraphQLTestHost.StartAsync();
        Throws(host, exception);

        var response = await host.ExecuteAsync(AccountsQuery);

        response.ErrorCode.Should().Be(code);
    }

    [Test]
    public async Task Execute_WhenValidationFails_ShouldReturnTheFieldErrors()
    {
        await using var host = await GraphQLTestHost.StartAsync();
        var validationResult = new ValidationResult([new ValidationFailure("ChatId", "Chat id is required")]);
        Throws(host, new BadRequestException("Invalid request", validationResult));

        var response = await host.ExecuteAsync(AccountsQuery);

        response.ErrorCode.Should().Be("BAD_REQUEST");
        response.FirstError.GetProperty("extensions").GetProperty("validationErrors").GetProperty("ChatId")[0]
            .GetString().Should().Be("Chat id is required");
    }

    [Test]
    public async Task Execute_WhenAnUnexpectedErrorHappensOutsideDevelopment_ShouldNotLeakDetails()
    {
        await using var host = await GraphQLTestHost.StartAsync();
        Throws(host, new InvalidOperationException(InternalDetail));

        var response = await host.ExecuteAsync(AccountsQuery);

        response.Body.Should().NotContain(InternalDetail).And.NotContainEquivalentOf("stackTrace");
    }

    [TestCase("Production")]
    [TestCase("Development")]
    public async Task Get_WhenItCarriesAnOperation_ShouldNotExecuteIt(string environment)
    {
        await using var host = await GraphQLTestHost.StartAsync(environment);
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"{GraphQLTestHost.Path}?query={Uri.EscapeDataString(AccountsQuery)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GraphQLTestHost.Token);

        using var response = await host.Client.SendAsync(request);

        (await response.Content.ReadAsStringAsync()).Should().NotContain("\"data\"");
        host.Mediator.Invocations.Should().BeEmpty();
    }

    [Test]
    public async Task QueryMethod_WhenItCarriesAnOperation_ShouldNotExecuteIt()
    {
        await using var host = await GraphQLTestHost.StartAsync();

        await host.ExecuteAsync(AccountsQuery, request =>
        {
            request.Method = new HttpMethod("QUERY");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GraphQLTestHost.Token);
        });

        host.Mediator.Invocations.Should().BeEmpty();
    }

    [Test]
    public async Task Introspection_WhenOutsideDevelopment_ShouldBeRefused()
    {
        await using var host = await GraphQLTestHost.StartAsync();

        var response = await host.ExecuteAsync(IntrospectionQuery);

        response.HasErrors.Should().BeTrue();
        response.Body.Should().NotContain("queryType\":");
    }

    [Test]
    public async Task Introspection_WhenInDevelopment_ShouldAnswer()
    {
        await using var host = await GraphQLTestHost.StartAsync(Environments.Development);

        var response = await host.ExecuteAsync(IntrospectionQuery);

        response.HasErrors.Should().BeFalse(response.Body);
        response.Data.GetProperty("__schema").GetProperty("queryType").GetProperty("name").GetString().Should().Be("Query");
    }

    [TestCase("Production", GraphQLTestHost.Path)]
    [TestCase("Production", GraphQLTestHost.Path + "?sdl")]
    [TestCase("Production", GraphQLTestHost.Path + "/schema.graphql")]
    [TestCase("Development", GraphQLTestHost.Path + "?sdl")]
    [TestCase("Development", GraphQLTestHost.Path + "/schema.graphql")]
    public async Task Get_WhenAskingForTheContractOrTheDeveloperPage_ShouldNotServeIt(string environment, string url)
    {
        await using var host = await GraphQLTestHost.StartAsync(environment);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.ParseAdd("text/html");

        using var response = await host.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        body.Should().NotContain("type Query");
        if (environment == Environments.Production)
        {
            response.IsSuccessStatusCode.Should().BeFalse(body);
        }
    }

    [Test]
    public async Task Get_WhenInDevelopment_ShouldServeTheDeveloperPage()
    {
        await using var host = await GraphQLTestHost.StartAsync(Environments.Development);
        using var request = new HttpRequestMessage(HttpMethod.Get, GraphQLTestHost.Path + "/");
        request.Headers.Accept.ParseAdd("text/html");

        using var response = await host.Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
    }

    [Test]
    public async Task Execute_WhenNestedDeeperThanTheLimit_ShouldBeRefused()
    {
        await using var host = await GraphQLTestHost.StartAsync();

        var response = await host.ExecuteAsync(DeepQuery);

        response.Body.Should().ContainEquivalentOf("depth");
        response.Body.Should().NotContain("\"data\":{");
    }

    [Test]
    public async Task Post_WhenTheCookieComesFromAForeignOrigin_ShouldAnswer403()
    {
        await using var host = await GraphQLTestHost.StartAsync();

        var response = await host.ExecuteAsync(AccountsQuery, request =>
        {
            request.Headers.Add("Cookie", CookieHeader);
            request.Headers.Add("Origin", ForeignOrigin);
        });

        response.StatusCode.Should().Be((int)HttpStatusCode.Forbidden);
        host.Mediator.Invocations.Should().BeEmpty();
    }

    [Test]
    public async Task Post_WhenTheCookieComesFromTheWebApp_ShouldExecute()
    {
        await using var host = await GraphQLTestHost.StartAsync();
        host.Mediator
            .Setup(x => x.Send(It.IsAny<IRequest<List<AccountDto>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var response = await host.ExecuteAsync(AccountsQuery, request =>
        {
            request.Headers.Add("Cookie", CookieHeader);
            request.Headers.Add("Origin", GraphQLTestHost.AllowedOrigin);
        });

        response.HasErrors.Should().BeFalse(response.Body);
        host.Mediator.Verify(x => x.Send(
            (IRequest<List<AccountDto>>)new GetAccountsQuery(GraphQLTestHost.AccountId), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestCase(null)]
    [TestCase("rest")]
    [TestCase("REST")]
    public async Task Post_WhenTheApiIsInRestMode_ShouldAnswer404(string? apiMode)
    {
        await using var host = await GraphQLTestHost.StartAsync(apiMode: apiMode);

        var response = await host.ExecuteAsync(AccountsQuery);

        response.StatusCode.Should().Be((int)HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Post_WhenTheModeIsWrittenWithCapitals_ShouldServeGraphQL()
    {
        await using var host = await GraphQLTestHost.StartAsync(apiMode: "GraphQL");

        var response = await host.ExecuteAsync(AccountsQuery, _ => { });

        response.ErrorCode.Should().Be("UNAUTHENTICATED");
    }

    private static void Throws(GraphQLTestHost host, Exception exception) =>
        host.Mediator
            .Setup(x => x.Send(It.IsAny<IRequest<List<AccountDto>>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);
}

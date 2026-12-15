using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using LetsTalk.Server.API.Tests.GraphQL;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace LetsTalk.Server.API.Tests;

/// <summary>
/// Every REST action is either mirrored in GraphQL, and then absent in GraphQL mode, or one of the exceptions
/// (spec 007, FR-014). A new action fails these tests until it is put in one of the two lists.
/// </summary>
[TestFixture]
public class ApiModeActionTests
{
    private static readonly string[] Mirrored =
    [
        "Account.GetAsync",
        "Call.GetCallSettingsAsync",
        "Call.HandleIncomingCallAsync",
        "Call.LogConnectionEstablishedAsync",
        "Call.LogRtcErrorAsync",
        "Call.StartOutgoingCallAsync",
        "Chat.GetAsync",
        "Chat.PostAsync",
        "Message.GetAsync",
        "Message.MarkAsReadAsync",
        "Message.PostAsync",
        "Profile.GetProfileAsync",
        "Profile.PutAsync"
    ];

    private static readonly string[] Exceptions =
    [
        "Authentication.EmailLoginAsync",
        "Authentication.GenerateLoginCodeAsync",
        "Authentication.LogoutAsync",
        "Authentication.RefreshAsync",
        "Message.SetImagePreviewAsync",
        "Message.SetLinkPreviewAsync"
    ];

    [Test]
    public async Task Actions_WhenInRestMode_ShouldAllBeServed()
    {
        await using var host = await GraphQLTestHost.StartAsync(apiMode: "rest");

        ActionsOf(host).Should().BeEquivalentTo(Mirrored.Concat(Exceptions));
    }

    [TestCase("graphql")]
    [TestCase("GraphQL")]
    public async Task Actions_WhenInGraphQLMode_ShouldBeTheExceptionsOnly(string mode)
    {
        await using var host = await GraphQLTestHost.StartAsync(apiMode: mode);

        ActionsOf(host).Should().BeEquivalentTo(Exceptions);
    }

    [TestCase("GET", "api/Account")]
    [TestCase("GET", "api/Chat")]
    [TestCase("GET", "api/Message/chat-1")]
    [TestCase("POST", "api/Message")]
    [TestCase("PATCH", "api/Message/MarkAsRead?chatId=chat-1&messageId=message-1")]
    [TestCase("PUT", "api/Profile")]
    [TestCase("GET", "api/Call/CallSettings")]
    public async Task MirroredRoute_WhenInGraphQLMode_ShouldAnswerNotFound(string method, string route)
    {
        await using var host = await GraphQLTestHost.StartAsync();
        using var request = new HttpRequestMessage(new HttpMethod(method), route)
        {
            Content = JsonContent.Create(new { })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GraphQLTestHost.Token);

        using var response = await host.Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        host.Mediator.Invocations.Should().BeEmpty();
    }

    [Test]
    public async Task PreviewCallback_WhenInGraphQLMode_ShouldStillBeServed()
    {
        await using var host = await GraphQLTestHost.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Patch, "api/Message/SetLinkPreview")
        {
            Content = JsonContent.Create(new { messageId = "message-1", chatId = "chat-1" })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GraphQLTestHost.BackgroundToken);

        using var response = await host.Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        host.Mediator.Invocations.Should().ContainSingle();
    }

    private static IEnumerable<string> ActionsOf(GraphQLTestHost host) =>
        host.Services.GetRequiredService<IActionDescriptorCollectionProvider>()
            .ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>()
            .Select(x => $"{x.ControllerName}.{x.MethodInfo.Name}");
}

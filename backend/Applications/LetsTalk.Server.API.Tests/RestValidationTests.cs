using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using LetsTalk.Server.API.Tests.GraphQL;

namespace LetsTalk.Server.API.Tests;

/// <summary>
/// An invalid REST request still gets the same answer now that the validation runs in the shared operations:
/// status 400 and a problem body with the field errors, and no command is sent (spec 007, FR-012, FR-017).
/// </summary>
[TestFixture]
public class RestValidationTests
{
    [TestCase("POST", "api/Chat", """{ "accountId": "" }""", "AccountId")]
    [TestCase("POST", "api/Message", """{ "chatId": "0", "text": "hello" }""", "ChatId")]
    [TestCase("PUT", "api/Profile", """{ "firstName": "Ann", "lastName": "" }""", "LastName")]
    public async Task MirroredAction_WhenTheRequestIsInvalid_ShouldAnswerBadRequestWithTheFieldErrors(
        string method, string route, string body, string field)
    {
        // Arrange
        await using var host = await GraphQLTestHost.StartAsync(apiMode: "rest");
        using var request = new HttpRequestMessage(new HttpMethod(method), route)
        {
            Content = new StringContent(body, MediaTypeHeaderValue.Parse("application/json"))
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GraphQLTestHost.Token);

        // Act
        using var response = await host.Client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("title").GetString().Should().Be("Invalid request");
        problem.GetProperty("type").GetString().Should().Be("BadRequestException");
        problem.GetProperty("errors").TryGetProperty(field, out _).Should().BeTrue(problem.GetRawText());
        host.Mediator.Invocations.Should().BeEmpty();
    }
}

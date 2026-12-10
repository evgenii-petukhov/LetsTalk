using FluentAssertions;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.Models.Dtos;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace LetsTalk.Server.API.Tests.GraphQL;

/// <summary>
/// Each request runs with the services of its own scope. A resolver that kept the operations of an earlier request
/// would call a mediator whose scope is already disposed (ObjectDisposedException on the second request).
/// </summary>
[TestFixture]
public class GraphQLRequestScopeTests
{
    private const int Requests = 3;

    [Test]
    public async Task Query_WhenAskedSeveralTimes_ShouldUseTheOperationsOfEachRequest()
    {
        // Arrange
        var created = new List<IProfileOperations>();
        await using var host = await GraphQLTestHost.StartAsync(configureServices: services =>
            services.AddScoped(_ =>
            {
                var operations = new Mock<IProfileOperations>();
                operations
                    .Setup(x => x.GetProfileAsync(GraphQLTestHost.AccountId, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new ProfileDto { Id = GraphQLTestHost.AccountId });
                created.Add(operations.Object);
                return operations.Object;
            }));

        // Act
        for (var i = 0; i < Requests; i++)
        {
            var response = await host.ExecuteAsync("{ profile { id } }");
            response.HasErrors.Should().BeFalse(response.Body);
        }

        // Assert
        created.Should().HaveCount(Requests);
    }

    [Test]
    public async Task Mutation_WhenSentSeveralTimes_ShouldUseTheOperationsOfEachRequest()
    {
        // Arrange
        var created = new List<IMessageOperations>();
        await using var host = await GraphQLTestHost.StartAsync(configureServices: services =>
            services.AddScoped(_ =>
            {
                var operations = new Mock<IMessageOperations>();
                created.Add(operations.Object);
                return operations.Object;
            }));

        // Act
        for (var i = 0; i < Requests; i++)
        {
            var response = await host.ExecuteAsync("mutation { markAsRead(chatId: \"chat-1\", messageId: \"message-1\") }");
            response.HasErrors.Should().BeFalse(response.Body);
        }

        // Assert
        created.Should().HaveCount(Requests);
    }
}

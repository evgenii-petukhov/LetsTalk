using MassTransit;
using Moq;

namespace LetsTalk.Server.Messaging.Tests;

[TestFixture]
public class CommitPerMessageTests
{
    [Test]
    public void UseCommitPerMessage_ShouldReportEveryMessageToTheBroker()
    {
        // Arrange
        var endpoint = new Mock<IKafkaTopicReceiveEndpointConfigurator>();

        // Act
        endpoint.Object.UseCommitPerMessage();

        // Assert
        endpoint.VerifySet(x => x.CheckpointMessageCount = 1, Times.Once);
    }
}

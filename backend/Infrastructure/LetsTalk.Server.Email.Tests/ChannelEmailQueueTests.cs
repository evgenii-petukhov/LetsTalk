using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.Email.Tests;

[TestFixture]
public class ChannelEmailQueueTests
{
    private const int Capacity = 2;
    private const string FirstSubject = "first";
    private const string SecondSubject = "second";
    private const string ThirdSubject = "third";

    private static ChannelEmailQueue CreateQueue() =>
        new(Options.Create(new EmailSettings { QueueCapacity = Capacity }));

    private static EmailMessage Message(string subject) => new("a@example.com", subject, "plain", "<p>html</p>");

    [Test]
    public async Task EnqueueAsync_WhenThereIsRoom_ShouldCompleteAndKeepTheMessage()
    {
        // Arrange
        var queue = CreateQueue();

        // Act
        await queue.EnqueueAsync(Message(FirstSubject), CancellationToken.None);

        // Assert
        queue.Reader.TryRead(out var message).Should().BeTrue();
        message!.Subject.Should().Be(FirstSubject);
    }

    [Test]
    public async Task EnqueueAsync_WhenTheQueueIsFull_ShouldThrowEmailQueueFullException()
    {
        // Arrange
        var queue = CreateQueue();
        await queue.EnqueueAsync(Message(FirstSubject), CancellationToken.None);
        await queue.EnqueueAsync(Message(SecondSubject), CancellationToken.None);

        // Act
        var act = () => queue.EnqueueAsync(Message(ThirdSubject), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<EmailQueueFullException>();
    }

    [Test]
    public async Task EnqueueAsync_WhenTheQueueWasFull_ShouldAcceptAMessageAgainAfterOneIsRead()
    {
        // Arrange
        var queue = CreateQueue();
        await queue.EnqueueAsync(Message(FirstSubject), CancellationToken.None);
        await queue.EnqueueAsync(Message(SecondSubject), CancellationToken.None);
        queue.Reader.TryRead(out _);

        // Act
        var act = () => queue.EnqueueAsync(Message(ThirdSubject), CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
    }

    [Test]
    public async Task EnqueueAsync_ShouldKeepTheOrder()
    {
        // Arrange
        var queue = CreateQueue();
        await queue.EnqueueAsync(Message(FirstSubject), CancellationToken.None);
        await queue.EnqueueAsync(Message(SecondSubject), CancellationToken.None);

        // Act
        queue.Reader.TryRead(out var first);
        queue.Reader.TryRead(out var second);

        // Assert
        first!.Subject.Should().Be(FirstSubject);
        second!.Subject.Should().Be(SecondSubject);
    }
}

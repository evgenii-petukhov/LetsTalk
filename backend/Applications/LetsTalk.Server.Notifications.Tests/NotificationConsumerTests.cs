using LetsTalk.Server.Models.Dtos;
using LetsTalk.Server.Models.Kafka;
using LetsTalk.Server.Notifications.Abstractions;
using LetsTalk.Server.Notifications.Handlers;
using MassTransit;
using Moq;

namespace LetsTalk.Server.Notifications.Tests;

[TestFixture]
public class NotificationConsumerTests
{
    private const string RecipientId = "recipient-1";

    private Mock<INotificationService> _notificationServiceMock;
    private Mock<IOfflineMessageEmailer> _emailerMock;
    private NotificationConsumer _consumer;

    [SetUp]
    public void SetUp()
    {
        _notificationServiceMock = new Mock<INotificationService>();
        _emailerMock = new Mock<IOfflineMessageEmailer>();
        _consumer = new NotificationConsumer(_notificationServiceMock.Object, _emailerMock.Object);
    }

    [Test]
    public async Task Consume_WhenTheNotificationCarriesAMessage_ShouldDeliverOnlyTheMessageAndOfferTheNotificationToTheEmailer()
    {
        // Arrange
        var notification = new Notification
        {
            RecipientId = RecipientId,
            RecipientEmail = "reader@example.com",
            SenderName = "Anna Smith",
            Message = new MessageDto { Id = "m-1", Text = "Hello" }
        };

        // Act
        await _consumer.Consume(Context(notification));

        // Assert
        _notificationServiceMock.Verify(
            x => x.SendNotificationAsync(RecipientId, notification.Message, nameof(MessageDto)),
            Times.Once);
        _notificationServiceMock.VerifyNoOtherCalls();
        _emailerMock.Verify(x => x.TryQueueAsync(notification, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Consume_WhenTheNotificationCarriesAMessage_ShouldDeliverBeforeOfferingTheEmail()
    {
        // Arrange
        var calls = new List<string>();
        _notificationServiceMock
            .Setup(x => x.SendNotificationAsync(It.IsAny<string>(), It.IsAny<MessageDto>(), It.IsAny<string>()))
            .Callback(() => calls.Add("delivered"))
            .Returns(Task.CompletedTask);
        _emailerMock
            .Setup(x => x.TryQueueAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .Callback(() => calls.Add("offered"))
            .Returns(Task.CompletedTask);

        // Act
        await _consumer.Consume(Context(new Notification { RecipientId = RecipientId, Message = new MessageDto() }));

        // Assert
        Assert.That(calls, Is.EqualTo(new[] { "delivered", "offered" }));
    }

    [Test]
    public async Task Consume_WhenTheNotificationCarriesNoMessage_ShouldDeliverAndNeverOfferTheEmail()
    {
        // Arrange
        var notification = new Notification
        {
            RecipientId = RecipientId,
            LinkPreview = new LinkPreviewDto(),
            ImagePreview = new ImagePreviewDto(),
            IncomingCall = new IncomingCallRequest(),
            EstablishConnection = new EstablishConnectionRequest()
        };

        // Act
        await _consumer.Consume(Context(notification));

        // Assert
        _notificationServiceMock.Verify(
            x => x.SendNotificationAsync(RecipientId, It.IsAny<It.IsAnyType>(), It.IsAny<string>()),
            Times.Exactly(4));
        _emailerMock.VerifyNoOtherCalls();
    }

    private static ConsumeContext<Notification> Context(Notification notification)
    {
        var context = new Mock<ConsumeContext<Notification>>();
        context.SetupGet(x => x.Message).Returns(notification);
        context.SetupGet(x => x.CancellationToken).Returns(CancellationToken.None);

        return context.Object;
    }
}

using System.Globalization;
using System.Text;
using Confluent.Kafka;
using FluentAssertions;
using MassTransit;
using Microsoft.Extensions.Logging;
using Moq;

namespace LetsTalk.Server.Messaging.Tests;

[TestFixture]
public class DeadLetterFilterTests
{
    private const string SourceTopic = "test-topic";
    private const string DeadLetterTopic = "test-topic-dlt";
    private const int Partition = 2;
    private const long Offset = 41;
    private const string SecretText = "secret text of the message";

    private static readonly byte[] Key = [1, 2, 3];
    private static readonly byte[] Body = [0, 255, 10];

    private readonly List<Message<byte[], byte[]>> _produced = [];
    private Mock<IProducer<byte[], byte[]>> _producer = null!;
    private Mock<ExceptionReceiveContext> _context = null!;
    private Mock<IPipe<ExceptionReceiveContext>> _next = null!;
    private ListLoggerProvider _logs = null!;
    private CancellationTokenSource _stop = null!;
    private DeadLetterFilter _filter = null!;

    [SetUp]
    public void SetUp()
    {
        _produced.Clear();
        _stop = new CancellationTokenSource();
        _logs = new ListLoggerProvider();
        _producer = new Mock<IProducer<byte[], byte[]>>();
        SetUpProducer(failures: 0);

        var kafka = new Mock<KafkaConsumeContext<byte[]>>();
        kafka.SetupGet(x => x.Key).Returns(Key);
        kafka.SetupGet(x => x.Topic).Returns(SourceTopic);
        kafka.SetupGet(x => x.Partition).Returns(Partition);
        kafka.SetupGet(x => x.Offset).Returns(Offset);
        var kafkaContext = kafka.Object;

        var headers = new Mock<MassTransit.Headers>();
        headers.Setup(x => x.GetAll()).Returns(
        [
            new KeyValuePair<string, object>("content-type", "application/json"),
            new KeyValuePair<string, object>("dlt-original-offset", "7")
        ]);

        var body = new Mock<MessageBody>();
        body.Setup(x => x.GetBytes()).Returns(Body);

        _context = new Mock<ExceptionReceiveContext>();
        _context.Setup(x => x.TryGetPayload(out kafkaContext!)).Returns(true);
        _context.SetupGet(x => x.TransportHeaders).Returns(headers.Object);
        _context.SetupGet(x => x.Body).Returns(body.Object);
        _context.SetupGet(x => x.Exception).Returns(new InvalidOperationException(SecretText));
        _context.SetupGet(x => x.CancellationToken).Returns(_stop.Token);
        _next = new Mock<IPipe<ExceptionReceiveContext>>();

        var factory = LoggerFactory.Create(x => x.AddProvider(_logs));
        _filter = new DeadLetterFilter(_producer.Object, DeadLetterTopic, factory.CreateLogger<DeadLetterFilter>());
    }

    [TearDown]
    public void TearDown()
    {
        _stop.Dispose();
        _logs.Dispose();
    }

    [Test]
    public async Task Send_WhenTheMessageFailed_ShouldStoreItUnchanged()
    {
        // Act
        await _filter.Send(_context.Object, _next.Object);

        // Assert
        var message = _produced.Should().ContainSingle().Subject;
        message.Key.Should().Equal(Key);
        message.Value.Should().Equal(Body);
        Header(message, "content-type").Should().Be("application/json");
        _next.Verify(x => x.Send(_context.Object), Times.Once);
    }

    [Test]
    public async Task Send_WhenTheMessageFailed_ShouldAddWhereItCameFromAndWhy()
    {
        // Act
        await _filter.Send(_context.Object, _next.Object);

        // Assert
        var message = _produced.Single();
        Header(message, "dlt-original-topic").Should().Be(SourceTopic);
        Header(message, "dlt-original-partition").Should().Be("2");
        // A header of an earlier dead letter is replaced
        Header(message, "dlt-original-offset").Should().Be("41");
        message.Headers.Count(x => x.Key == "dlt-original-offset").Should().Be(1);
        Header(message, "dlt-error-type").Should().Be(typeof(InvalidOperationException).FullName);
        Header(message, "dlt-error-message").Should().Be(SecretText);
        DateTimeOffset.Parse(Header(message, "dlt-time"), CultureInfo.InvariantCulture)
            .Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task Send_WhenTheMessageIsStored_ShouldLogItsPlaceWithoutTheErrorMessage()
    {
        // Act
        await _filter.Send(_context.Object, _next.Object);

        // Assert
        _logs.Entries.Should().ContainSingle()
            .Which.Text.Should().Contain(DeadLetterTopic).And.Contain(SourceTopic).And.Contain("41")
            .And.Contain(nameof(InvalidOperationException)).And.NotContain(SecretText);
    }

    [Test]
    public async Task Send_WhenTheTopicCannotBeWritten_ShouldTryAgainUntilItCan()
    {
        // Arrange
        SetUpProducer(failures: 1);

        // Act
        await _filter.Send(_context.Object, _next.Object);

        // Assert
        _produced.Should().HaveCount(2);
        _next.Verify(x => x.Send(_context.Object), Times.Once);
        _logs.Entries.Should().Contain(x => x.Level == LogLevel.Error);
    }

    [Test]
    public async Task Send_WhenTheServiceStopsBeforeTheMessageIsStored_ShouldNotCountItAsDone()
    {
        // Arrange
        SetUpProducer(failures: int.MaxValue);
        _stop.CancelAfter(TimeSpan.FromMilliseconds(200));

        // Act
        var act = () => _filter.Send(_context.Object, _next.Object);

        // Assert: the cancellation gets through, so the message is not confirmed
        await act.Should().ThrowAsync<OperationCanceledException>();
        _next.Verify(x => x.Send(It.IsAny<ExceptionReceiveContext>()), Times.Never);
    }

    [Test]
    public async Task Send_WhenTheServiceStopsWhileAWriteFails_ShouldEndWithTheCancellation()
    {
        // Arrange
        _producer
            .Setup(x => x.ProduceAsync(DeadLetterTopic, It.IsAny<Message<byte[], byte[]>>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                _stop.Cancel();
                return Task.FromException<DeliveryResult<byte[], byte[]>>(new KafkaException(ErrorCode.Local_MsgTimedOut));
            });

        // Act
        var act = () => _filter.Send(_context.Object, _next.Object);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private static string Header(Message<byte[], byte[]> message, string name)
    {
        return Encoding.UTF8.GetString(message.Headers.GetLastBytes(name));
    }

    private void SetUpProducer(int failures)
    {
        _producer
            .Setup(x => x.ProduceAsync(DeadLetterTopic, It.IsAny<Message<byte[], byte[]>>(), It.IsAny<CancellationToken>()))
            .Returns((string _, Message<byte[], byte[]> message, CancellationToken _) =>
            {
                _produced.Add(message);
                return _produced.Count <= failures
                    ? Task.FromException<DeliveryResult<byte[], byte[]>>(new KafkaException(ErrorCode.Local_MsgTimedOut))
                    : Task.FromResult(new DeliveryResult<byte[], byte[]>());
            });
    }
}

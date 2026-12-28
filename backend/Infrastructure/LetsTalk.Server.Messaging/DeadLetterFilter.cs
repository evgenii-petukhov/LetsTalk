using System.Globalization;
using System.Text;
using Confluent.Kafka;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace LetsTalk.Server.Messaging;

/// <summary>
/// Stores a failed Kafka message in the dead letter topic of its topic, with the key, content and headers it came
/// with, and the place it came from and the reason in <c>dlt-</c> headers (spec 012, FR-004 and FR-005).
/// - It does not give up while the message may still be confirmed (the message after it would move the offset past
///   this one, and it would be lost, FR-006).
/// </summary>
public sealed partial class DeadLetterFilter(
    IProducer<byte[], byte[]> producer,
    string deadLetterTopic,
    ILogger<DeadLetterFilter> logger) : IFilter<ExceptionReceiveContext>
{
    private const int MaxErrorMessageLength = 1000;

    private static readonly TimeSpan FirstPause = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxPause = TimeSpan.FromSeconds(30);

    private readonly IProducer<byte[], byte[]> _producer = producer;
    private readonly string _deadLetterTopic = deadLetterTopic;
    private readonly ILogger<DeadLetterFilter> _logger = logger;

    public async Task Send(ExceptionReceiveContext context, IPipe<ExceptionReceiveContext> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (!context.TryGetPayload<KafkaConsumeContext<byte[]>>(out var source))
        {
            throw new InvalidOperationException("Only a message of a Kafka topic with a key of bytes has a dead letter topic.");
        }

        var errorType = context.Exception.GetType().FullName!;
        await StoreAsync(CreateMessage(context, source, errorType), source, context.CancellationToken);
        LogStored(source.Topic, source.Partition, source.Offset, errorType, _deadLetterTopic);

        await next.Send(context);
    }

    public void Probe(ProbeContext context)
    {
        context.CreateFilterScope("deadLetterTopic");
    }

    private static Message<byte[], byte[]> CreateMessage(
        ExceptionReceiveContext context,
        KafkaConsumeContext<byte[]> source,
        string errorType)
    {
        var headers = new Confluent.Kafka.Headers();
        foreach (var (name, value) in context.TransportHeaders.GetAll())
        {
            headers.Add(name, value is null ? null : Encode(Convert.ToString(value, CultureInfo.InvariantCulture)!));
        }

        var errorMessage = context.Exception.Message;
        Set(headers, "dlt-original-topic", source.Topic);
        Set(headers, "dlt-original-partition", source.Partition.ToString(CultureInfo.InvariantCulture));
        Set(headers, "dlt-original-offset", source.Offset.ToString(CultureInfo.InvariantCulture));
        Set(headers, "dlt-error-type", errorType);
        Set(headers, "dlt-error-message", errorMessage[..Math.Min(errorMessage.Length, MaxErrorMessageLength)]);
        Set(headers, "dlt-time", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));

        return new Message<byte[], byte[]>
        {
            Key = source.Key,
            Value = context.Body.GetBytes(),
            Headers = headers
        };
    }

    // A message that was a dead letter before has these headers already
    private static void Set(Confluent.Kafka.Headers headers, string name, string value)
    {
        headers.Remove(name);
        headers.Add(name, Encode(value));
    }

    private static byte[] Encode(string value) => Encoding.UTF8.GetBytes(value);

    private async Task StoreAsync(
        Message<byte[], byte[]> message,
        KafkaConsumeContext source,
        CancellationToken cancellationToken)
    {
        var pause = FirstPause;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await _producer.ProduceAsync(_deadLetterTopic, message, cancellationToken);
                return;
            }
            catch (Exception e)
            {
                // A write that fails during a stop ends as a cancellation
                cancellationToken.ThrowIfCancellationRequested();
                LogNotStored(source.Topic, source.Partition, source.Offset, e.GetType().Name, _deadLetterTopic, pause);
            }

            await Task.Delay(pause, cancellationToken);
            pause = TimeSpan.FromTicks(Math.Min(pause.Ticks * 2, MaxPause.Ticks));
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "A message of {Topic} is stored as a dead letter in {DeadLetterTopic}. Partition: {Partition}, offset: {Offset}, error: {ErrorType}")]
    private partial void LogStored(string topic, int partition, long offset, string errorType, string deadLetterTopic);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "A dead letter of {Topic} cannot be written to {DeadLetterTopic}, next attempt in {Pause}. Partition: {Partition}, offset: {Offset}, error: {ErrorType}")]
    private partial void LogNotStored(
        string topic,
        int partition,
        long offset,
        string errorType,
        string deadLetterTopic,
        TimeSpan pause);
}

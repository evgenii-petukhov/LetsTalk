using MassTransit;
using Microsoft.Extensions.Logging;

namespace LetsTalk.Server.Messaging;

/// <summary>
/// Logs each retry and each final failure with the place of the message and the type of the error (spec 012, FR-007).
/// - The error message and the content are left out (they may hold a token, an address or message text).
/// </summary>
public sealed partial class ConsumerRetryLog(ILogger<ConsumerRetryLog> logger) : IRetryObserver
{
    private readonly ILogger<ConsumerRetryLog> _logger = logger;

    public Task PostCreate<T>(RetryPolicyContext<T> context)
        where T : class, PipeContext
    {
        return Task.CompletedTask;
    }

    /// <summary>An attempt failed and another one follows.</summary>
    public Task PostFault<T>(RetryContext<T> context)
        where T : class, PipeContext
    {
        var (address, partition, offset) = PlaceOf(context.Context);
        LogRetry(address, partition, offset, context.Exception.GetType().Name);
        return Task.CompletedTask;
    }

    public Task PreRetry<T>(RetryContext<T> context)
        where T : class, PipeContext
    {
        return Task.CompletedTask;
    }

    /// <summary>The last attempt failed.</summary>
    public Task RetryFault<T>(RetryContext<T> context)
        where T : class, PipeContext
    {
        var (address, partition, offset) = PlaceOf(context.Context);
        LogFailure(address, partition, offset, context.Exception.GetType().Name);
        return Task.CompletedTask;
    }

    public Task RetryComplete<T>(RetryContext<T> context)
        where T : class, PipeContext
    {
        return Task.CompletedTask;
    }

    // Only Kafka has a partition and an offset; the address names the topic or the queue in both modes
    private static (Uri? Address, int? Partition, long? Offset) PlaceOf(PipeContext context)
    {
        var address = context.TryGetPayload<ConsumeContext>(out var consumeContext)
            ? consumeContext.ReceiveContext.InputAddress
            : null;

        return context.TryGetPayload<KafkaConsumeContext>(out var kafka)
            ? (address, kafka.Partition, kafka.Offset)
            : (address, null, null);
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "A message of {Address} failed and is handled again. Partition: {Partition}, offset: {Offset}, error: {ErrorType}")]
    private partial void LogRetry(Uri? address, int? partition, long? offset, string errorType);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "A message of {Address} failed on the last attempt. Partition: {Partition}, offset: {Offset}, error: {ErrorType}")]
    private partial void LogFailure(Uri? address, int? partition, long? offset, string errorType);
}

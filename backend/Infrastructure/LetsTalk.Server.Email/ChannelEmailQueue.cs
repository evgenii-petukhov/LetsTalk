using System.Threading.Channels;
using LetsTalk.Server.Configuration.Models;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.Email;

/// <summary>
/// The queue between the request that asks for an email and the background job that sends it. It lives in the memory
/// of the API, so a waiting email is lost when the API stops (the trade-off accepted in spec 010).
/// </summary>
public class ChannelEmailQueue(IOptions<EmailSettings> options) : IEmailQueue
{
    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(options.Value.QueueCapacity)
        {
            SingleReader = true,
            FullMode = BoundedChannelFullMode.Wait
        });

    /// <summary>The reading side, for the background job.</summary>
    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    public Task EnqueueAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        // TryWrite never waits, so a request is never held back by a slow mail server
        return _channel.Writer.TryWrite(message)
            ? Task.CompletedTask
            : throw new EmailQueueFullException();
    }
}

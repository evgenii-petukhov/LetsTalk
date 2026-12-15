namespace LetsTalk.Server.Email;

public interface IEmailQueue
{
    /// <summary>
    /// Puts an email on the queue and returns without waiting for the mail server (spec 010, FR-001).
    /// </summary>
    /// <exception cref="EmailQueueFullException">The queue is full (spec 010, FR-005).</exception>
    Task EnqueueAsync(EmailMessage message, CancellationToken cancellationToken);
}

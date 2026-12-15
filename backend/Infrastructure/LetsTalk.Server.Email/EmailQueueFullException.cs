namespace LetsTalk.Server.Email;

/// <summary>The queue holds as many emails as it may, so the new one is refused instead of dropped (spec 010, FR-005).</summary>
public class EmailQueueFullException : Exception
{
    public EmailQueueFullException()
        : base("The email queue is full.")
    {
    }

    public EmailQueueFullException(string message)
        : base(message)
    {
    }

    public EmailQueueFullException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

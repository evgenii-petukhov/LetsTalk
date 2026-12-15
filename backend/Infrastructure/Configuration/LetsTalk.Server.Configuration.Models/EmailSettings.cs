namespace LetsTalk.Server.Configuration.Models;

public class EmailSettings
{
    public string? SenderEmail { get; set; }

    public string? SenderName { get; set; }

    public string? Server { get; set; }

    public int Port { get; set; }

    public string? UserName { get; set; }

    public string? Password { get; set; }

    /// <summary>How many times one email is tried before it is given up (spec 010, FR-004).</summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>The wait before the second attempt; each further wait is twice as long (spec 010, FR-004).</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How many emails may wait for the background job; one more is refused (spec 010, FR-005).</summary>
    public int QueueCapacity { get; set; } = 1000;
}

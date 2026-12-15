using Microsoft.Extensions.Logging;

namespace LetsTalk.Server.Email;

/// <summary>
/// Used in Development when the mail settings are missing (spec 010, FR-012): the email is discarded, so the request
/// for a sign-in code still succeeds. Nothing about the email is logged.
/// </summary>
public partial class DisabledEmailQueue(ILogger<DisabledEmailQueue> logger) : IEmailQueue
{
    private readonly ILogger<DisabledEmailQueue> _logger = logger;

    public Task EnqueueAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        LogDiscarded(_logger);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "An email was discarded because emails are disabled")]
    private static partial void LogDiscarded(ILogger logger);
}

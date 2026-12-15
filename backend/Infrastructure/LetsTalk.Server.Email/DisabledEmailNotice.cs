using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LetsTalk.Server.Email;

/// <summary>Logs, once at the start, that emails are disabled and which settings are missing (spec 010, AS4.3).</summary>
public partial class DisabledEmailNotice(IReadOnlyList<string> problems, ILogger<DisabledEmailNotice> logger) : IHostedService
{
    private readonly IReadOnlyList<string> _problems = problems;
    private readonly ILogger<DisabledEmailNotice> _logger = logger;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // The problems name keys only; the validator never puts a value into a message
        LogDisabled(_logger, string.Join(" ", _problems));
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Emails are disabled in Development, so sign-in codes are not sent. {Problems}")]
    private static partial void LogDisabled(ILogger logger, string problems);
}

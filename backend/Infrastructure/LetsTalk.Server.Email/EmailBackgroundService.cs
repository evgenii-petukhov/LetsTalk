using LetsTalk.Server.Configuration.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.Email;

/// <summary>
/// Sends the emails that the API has queued, one at a time, and repeats a failed attempt with a growing wait
/// (spec 010, FR-004). A message that fails every attempt is logged and dropped, and the next one is sent (FR-006).
/// On a stop the waiting emails are abandoned (FR-007). The logs never carry the address, the subject, the body
/// or the text of the mail library's error, which may hold the address (FR-008).
/// </summary>
public partial class EmailBackgroundService(
    ChannelEmailQueue queue,
    IEmailSender sender,
    IOptions<EmailSettings> options,
    TimeProvider timeProvider,
    ILogger<EmailBackgroundService> logger) : BackgroundService
{
    // A mail server can hang, and the single reader would then hold every email behind it.
    public static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(30);

    private readonly ChannelEmailQueue _queue = queue;
    private readonly IEmailSender _sender = sender;
    private readonly EmailSettings _settings = options.Value;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<EmailBackgroundService> _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var message in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                await SendWithRetriesAsync(message, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is shutting down
        }
    }

    private async Task SendWithRetriesAsync(EmailMessage message, CancellationToken stoppingToken)
    {
        for (var attempt = 1; attempt <= _settings.MaxAttempts; attempt++)
        {
            using var timeout = new CancellationTokenSource(AttemptTimeout, _timeProvider);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, timeout.Token);

            try
            {
                await _sender.SendAsync(message, linked.Token);
                LogSent(_logger, attempt);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                if (attempt == _settings.MaxAttempts)
                {
                    LogGaveUp(_logger, attempt, ex.GetType().Name);
                    return;
                }

                LogAttemptFailed(_logger, attempt, _settings.MaxAttempts, ex.GetType().Name);
            }

            // The wait doubles after every failed attempt
            await Task.Delay(_settings.RetryDelay * Math.Pow(2, attempt - 1), _timeProvider, stoppingToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "An email was sent on attempt {Attempt}")]
    private static partial void LogSent(ILogger logger, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending an email failed on attempt {Attempt} of {MaxAttempts} ({ErrorType}), it will be tried again")]
    private static partial void LogAttemptFailed(ILogger logger, int attempt, int maxAttempts, string errorType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Sending an email failed on all {Attempts} attempts ({ErrorType}), it is dropped")]
    private static partial void LogGaveUp(ILogger logger, int attempts, string errorType);
}

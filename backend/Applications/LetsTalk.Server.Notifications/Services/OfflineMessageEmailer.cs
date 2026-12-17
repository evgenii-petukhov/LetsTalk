using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Email;
using LetsTalk.Server.Models.Kafka;
using LetsTalk.Server.Notifications.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.Notifications.Services;

/// <summary>
/// Queues the email about a new message for a recipient who has no open connection (spec 011, FR-002).
/// - It never fails because of the email: a message was delivered already, and the broker would repeat it (FR-008).
/// - It logs the error type only, never the address, the name or the text (FR-009).
/// </summary>
public partial class OfflineMessageEmailer(
    IConnectionManager connectionManager,
    IEmailQueue emailQueue,
    IOptions<ApplicationUrlSettings> applicationUrls,
    ILogger<OfflineMessageEmailer> logger) : IOfflineMessageEmailer
{
    private readonly IConnectionManager _connectionManager = connectionManager;
    private readonly IEmailQueue _emailQueue = emailQueue;
    private readonly ApplicationUrlSettings _applicationUrls = applicationUrls.Value;
    private readonly ILogger<OfflineMessageEmailer> _logger = logger;

    public async Task TryQueueAsync(Notification notification, CancellationToken cancellationToken)
    {
        // The API leaves the address out unless the new message is the first unread one of its chat (spec 011, FR-006)
        if (string.IsNullOrWhiteSpace(notification.RecipientEmail)
            || notification.Message == null
            || _connectionManager.GetConnectionIds(notification.RecipientId!).Count > 0)
        {
            return;
        }

        try
        {
            var email = NewMessageEmailBuilder.Build(
                notification.RecipientEmail,
                notification.SenderName,
                notification.Message.Text,
                notification.Message.Image != null,
                _applicationUrls.Frontend);

            await _emailQueue.EnqueueAsync(email, cancellationToken);
            LogQueued();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailed(ex.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "An email about a missed message was queued")]
    private partial void LogQueued();

    [LoggerMessage(Level = LogLevel.Warning, Message = "An email about a missed message could not be queued: {ErrorType}")]
    private partial void LogFailed(string errorType);
}

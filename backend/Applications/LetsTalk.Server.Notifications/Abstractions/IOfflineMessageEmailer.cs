using LetsTalk.Server.Models.Kafka;

namespace LetsTalk.Server.Notifications.Abstractions;

public interface IOfflineMessageEmailer
{
    /// <summary>
    /// Queues the email about a new message when its recipient has no open connection and the notification
    /// carries the data for it (spec 011, FR-002). It never fails because of the email (FR-008).
    /// </summary>
    Task TryQueueAsync(Notification notification, CancellationToken cancellationToken);
}

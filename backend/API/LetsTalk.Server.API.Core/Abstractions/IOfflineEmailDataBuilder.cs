using LetsTalk.Server.API.Core.Models;

namespace LetsTalk.Server.API.Core.Abstractions;

public interface IOfflineEmailDataBuilder
{
    /// <summary>Returns the data when the new message is the first unread one of the chat, otherwise null.</summary>
    Task<OfflineEmailData?> BuildAsync(string recipientId, string senderId, string chatId, CancellationToken cancellationToken);
}

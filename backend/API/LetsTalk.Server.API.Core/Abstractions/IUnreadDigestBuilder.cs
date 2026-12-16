using LetsTalk.Server.API.Core.Models;

namespace LetsTalk.Server.API.Core.Abstractions;

public interface IUnreadDigestBuilder
{
    /// <summary>Returns the digest when the new message is the first unread one of the chat, otherwise null.</summary>
    Task<UnreadDigest?> BuildAsync(string recipientId, string chatId, CancellationToken cancellationToken);
}

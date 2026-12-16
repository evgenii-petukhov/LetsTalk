using LetsTalk.Server.API.Core.Abstractions;
using LetsTalk.Server.API.Core.Models;
using LetsTalk.Server.Models.Kafka;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using Microsoft.Extensions.Logging;

namespace LetsTalk.Server.API.Core.Services;

/// <summary>
/// Collects what the email about a missed message shows (spec 011, FR-004 and FR-006).
/// - It answers null unless the new message is the only unread one of its chat (the stored read state decides,
///   so the Notifications service keeps no memory of sent emails).
/// - It never throws: the message is already saved, and a failed request would make the client send it again
///   (the failure is logged by its type only, because the text of an exception may carry an address or a name).
/// </summary>
public partial class UnreadDigestBuilder(
    IChatAgnosticService chatAgnosticService,
    IMessageAgnosticService messageAgnosticService,
    IProfileAgnosticService profileAgnosticService,
    ILogger<UnreadDigestBuilder> logger) : IUnreadDigestBuilder
{
    private const int MaxChats = 10;

    private readonly IChatAgnosticService _chatAgnosticService = chatAgnosticService;
    private readonly IMessageAgnosticService _messageAgnosticService = messageAgnosticService;
    private readonly IProfileAgnosticService _profileAgnosticService = profileAgnosticService;
    private readonly ILogger<UnreadDigestBuilder> _logger = logger;

    public async Task<UnreadDigest?> BuildAsync(string recipientId, string chatId, CancellationToken cancellationToken)
    {
        try
        {
            return await BuildCoreAsync(recipientId, chatId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogBuildFailed(ex.GetType().Name);
            return null;
        }
    }

    private async Task<UnreadDigest?> BuildCoreAsync(string recipientId, string chatId, CancellationToken cancellationToken)
    {
        // The profile first: it is one cheap read, and a recipient without an address needs no chat query
        var profile = await _profileAgnosticService.GetByIdAsync(recipientId, cancellationToken);
        if (string.IsNullOrWhiteSpace(profile.Email))
        {
            return null;
        }

        var chats = await _chatAgnosticService.GetChatsAsync(recipientId, cancellationToken);
        if (chats.FirstOrDefault(x => string.Equals(x.Id, chatId, StringComparison.Ordinal))?.UnreadCount != 1)
        {
            return null;
        }

        var senderNames = new Dictionary<string, string>(StringComparer.Ordinal);
        var summaries = new List<UnreadChatSummary>();
        var unreadChats = chats
            .Where(x => x.UnreadCount > 0)
            .OrderByDescending(x => x.LastMessageDate)
            .Take(MaxChats);

        foreach (var chat in unreadChats)
        {
            var latest = (await _messageAgnosticService.GetPagedAsync(chat.Id!, 0, 1, cancellationToken))
                .LastOrDefault();
            if (latest == null)
            {
                continue;
            }

            summaries.Add(new UnreadChatSummary
            {
                ChatName = chat.ChatName,
                UnreadCount = chat.UnreadCount ?? 0,
                SenderName = await GetSenderNameAsync(latest.SenderId!, senderNames, cancellationToken),
                Text = latest.Text ?? string.Empty,
                HasImage = latest.Image != null,
                LastMessageDate = chat.LastMessageDate ?? 0
            });
        }

        return new UnreadDigest(profile.Email, summaries);
    }

    private async Task<string> GetSenderNameAsync(
        string senderId,
        Dictionary<string, string> cache,
        CancellationToken cancellationToken)
    {
        if (!cache.TryGetValue(senderId, out var name))
        {
            var profile = await _profileAgnosticService.GetByIdAsync(senderId, cancellationToken);
            name = string.Join(
                ' ',
                new[] { profile.FirstName?.Trim(), profile.LastName?.Trim() }.Where(x => !string.IsNullOrEmpty(x)));
            cache[senderId] = name;
        }

        return name;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The unread chats for the email could not be read: {ErrorType}")]
    private partial void LogBuildFailed(string errorType);
}

using LetsTalk.Server.API.Core.Abstractions;
using LetsTalk.Server.API.Core.Models;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using Microsoft.Extensions.Logging;

namespace LetsTalk.Server.API.Core.Services;

/// <summary>
/// Collects what the email about a missed message needs besides the message (spec 011, FR-005 and FR-006).
/// - It answers null unless the new message is the only unread one of its chat (the stored read state decides,
///   so the Notifications service keeps no memory of sent emails).
/// - It never throws: the message is already saved, and a failed request would make the client send it again
///   (the failure is logged by its type only, because the text of an exception may carry an address or a name).
/// </summary>
public partial class OfflineEmailDataBuilder(
    IChatAgnosticService chatAgnosticService,
    IProfileAgnosticService profileAgnosticService,
    ILogger<OfflineEmailDataBuilder> logger) : IOfflineEmailDataBuilder
{
    private readonly IChatAgnosticService _chatAgnosticService = chatAgnosticService;
    private readonly IProfileAgnosticService _profileAgnosticService = profileAgnosticService;
    private readonly ILogger<OfflineEmailDataBuilder> _logger = logger;
    private readonly Dictionary<string, string> _senderNames = new(StringComparer.Ordinal);

    public async Task<OfflineEmailData?> BuildAsync(
        string recipientId,
        string senderId,
        string chatId,
        CancellationToken cancellationToken)
    {
        try
        {
            return await BuildCoreAsync(recipientId, senderId, chatId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogBuildFailed(ex.GetType().Name);
            return null;
        }
    }

    private async Task<OfflineEmailData?> BuildCoreAsync(
        string recipientId,
        string senderId,
        string chatId,
        CancellationToken cancellationToken)
    {
        // The profile first: it is one cheap read, and a recipient without an address needs no count
        var recipient = await _profileAgnosticService.GetByIdAsync(recipientId, cancellationToken);
        if (string.IsNullOrWhiteSpace(recipient.Email))
        {
            return null;
        }

        var unread = await _chatAgnosticService.GetUnreadCountAsync(chatId, recipientId, cancellationToken);
        if (unread != 1)
        {
            return null;
        }

        return new OfflineEmailData(recipient.Email, await GetSenderNameAsync(senderId, cancellationToken));
    }

    // One instance serves one request, so the sender is read once however many recipients there are
    private async Task<string> GetSenderNameAsync(string senderId, CancellationToken cancellationToken)
    {
        if (!_senderNames.TryGetValue(senderId, out var name))
        {
            var profile = await _profileAgnosticService.GetByIdAsync(senderId, cancellationToken);
            name = string.Join(
                ' ',
                new[] { profile.FirstName?.Trim(), profile.LastName?.Trim() }.Where(x => !string.IsNullOrEmpty(x)));
            _senderNames[senderId] = name;
        }

        return name;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The data for the email about a missed message could not be read: {ErrorType}")]
    private partial void LogBuildFailed(string errorType);
}

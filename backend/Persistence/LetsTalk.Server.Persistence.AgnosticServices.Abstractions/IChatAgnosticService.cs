using LetsTalk.Server.Persistence.AgnosticServices.Models;

namespace LetsTalk.Server.Persistence.AgnosticServices.Abstractions;

public interface IChatAgnosticService
{
    Task<List<ChatServiceModel>> GetChatsAsync(string accountId, CancellationToken cancellationToken = default);

    Task<List<string>> GetChatMemberAccountIdsAsync(string chatId, CancellationToken cancellationToken = default);

    Task<List<string>> GetAccountIdsInIndividualChatsAsync(string accountId, CancellationToken cancellationToken = default);

    Task<bool> IsChatIdValidAsync(string id, CancellationToken cancellationToken = default);

    Task<string> CreateIndividualChatAsync(IEnumerable<string> accountIds, CancellationToken cancellationToken = default);

    Task<bool> IsAccountChatMemberAsync(string chatId, string accountId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the messages of one chat that the account did not send and has not read (spec 011, FR-011): the rule
    /// of <see cref="GetChatsAsync"/>, without computing the other chats of the account.
    /// </summary>
    Task<int> GetUnreadCountAsync(string chatId, string accountId, CancellationToken cancellationToken = default);
}

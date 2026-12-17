using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Persistence.MongoDB.Models;
using LetsTalk.Server.Persistence.MongoDB.Repository.Abstractions;
using LetsTalk.Server.Persistence.MongoDB.Repository.Abstractions.Models;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LetsTalk.Server.Persistence.MongoDB.Repository;

public class ChatRepository : IChatRepository
{
    private readonly IMongoCollection<Chat> _chatCollection;
    private readonly IMongoCollection<Message> _messageCollection;
    private readonly IMongoCollection<ChatMessageStatus> _chatMessageStatusCollection;

    public ChatRepository(
        IMongoClient mongoClient,
        IOptions<MongoDBSettings> mongoDBSettings)
    {
        var mongoDatabase = mongoClient.GetDatabase(mongoDBSettings.Value.DatabaseName);
        _chatCollection = mongoDatabase.GetCollection<Chat>(nameof(Chat));
        _messageCollection = mongoDatabase.GetCollection<Message>(nameof(Message));
        _chatMessageStatusCollection = mongoDatabase.GetCollection<ChatMessageStatus>(nameof(ChatMessageStatus));
    }

    public Task<List<Chat>> GetChatsByAccountIdAsync(string accountId, CancellationToken cancellationToken = default)
    {
        return _chatCollection
            .Find(Builders<Chat>.Filter.Where(x => x.AccountIds!.Contains(accountId)))
            .ToListAsync(cancellationToken);
    }

    public Dictionary<string, ChatMetric> GetChatMetrics(string accountId, CancellationToken cancellationToken = default)
    {
        return _chatCollection
            .AsQueryable()
            .Where(x => x.AccountIds!.Contains(accountId))
            .GroupJoin(_messageCollection.AsQueryable(), x => x.Id, x => x.ChatId, (x, y) => new
            {
                ChatId = x.Id,
                Messages = y
            })
            .SelectMany(x => x.Messages.DefaultIfEmpty(), (x, y) => new
            {
                x.ChatId,
                Message = y
            })
            .GroupJoin(
                _chatMessageStatusCollection.AsQueryable(),
                x => x.Message!.Id,
                x => x.MessageId,
                (x, statuses) => new
                {
                    x.ChatId,
                    x.Message,
                    Statuses = statuses
                })
            .SelectMany(x => x.Statuses.Where(s => s.AccountId == accountId).DefaultIfEmpty(), (x, status) => new
            {
                x.ChatId,
                x.Message,
                status!.DateReadUnix
            })
            .GroupBy(x => x.ChatId)
            .Select(g => new
            {
                ChatId = g.Key,
                LastMessageDate = g.Max(x => x.Message!.DateCreatedUnix),
                LastReadMessageDate = g.First(x => x.DateReadUnix == g.Max(m => m.DateReadUnix)).Message!.DateCreatedUnix,
                Messages = g.Select(x => x.Message).ToList()
            })
            .Select(x => new ChatMetric
            {
                ChatId = x.ChatId,
                LastMessageDate = x.LastMessageDate,
                LastMessageId = x.Messages.First(m => m!.DateCreatedUnix == x.LastMessageDate)!.Id,
                UnreadCount = x.Messages.Count(m => m!.DateCreatedUnix > x.LastReadMessageDate && m!.SenderId != accountId)
            })
            .ToDictionary(x => x.ChatId!, StringComparer.Ordinal);
    }

    public async Task<int> GetUnreadCountAsync(string chatId, string accountId, CancellationToken cancellationToken = default)
    {
        // The rule of GetChatMetrics for one chat: a message is unread when somebody else sent it and it is newer
        // than the message that the account marked as read most recently in the chat (spec 011, FR-011)
        var lastReadMessageId = await _chatMessageStatusCollection
            .Find(Builders<ChatMessageStatus>.Filter.Where(x => x.ChatId == chatId && x.AccountId == accountId))
            .SortByDescending(x => x.DateReadUnix)
            .Limit(1)
            .Project(x => x.MessageId)
            .FirstOrDefaultAsync(cancellationToken);

        var lastReadDate = lastReadMessageId == null
            ? 0
            : await _messageCollection
                .Find(Builders<Message>.Filter.Eq(x => x.Id, lastReadMessageId))
                .Project(x => x.DateCreatedUnix)
                .FirstOrDefaultAsync(cancellationToken) ?? 0;

        var unread = await _messageCollection.CountDocumentsAsync(
            Builders<Message>.Filter.Where(x => x.ChatId == chatId
                && x.SenderId != accountId
                && x.DateCreatedUnix > lastReadDate),
            cancellationToken: cancellationToken);

        return (int)unread;
    }

    public async Task<List<string>> GetChatMemberAccountIdsAsync(string chatId, CancellationToken cancellationToken = default)
    {
        var chat = await _chatCollection
            .Find(Builders<Chat>.Filter.Eq(x => x.Id, chatId))
            .FirstOrDefaultAsync(cancellationToken);

        return chat.AccountIds!;
    }

    public Task<bool> IsChatIdValidAsync(string id, CancellationToken cancellationToken = default)
    {
        return IsValidObjectId(id)
            ? _chatCollection
                .Find(Builders<Chat>.Filter.Eq(x => x.Id, id))
                .AnyAsync(cancellationToken)
            : Task.FromResult(false);
    }

    public Task<Chat> GetIndividualChatByAccountIdsAsync(IEnumerable<string> accountIds, CancellationToken cancellationToken = default)
    {
        return _chatCollection
            .Aggregate()
            .Match(c => c.IsIndividual && c.AccountIds!.All(accountId => accountIds.Contains(accountId)))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Chat> CreateIndividualChatAsync(IEnumerable<string> accountIds, CancellationToken cancellationToken = default)
    {
        var chat = new Chat
        {
            IsIndividual = true,
            AccountIds = [.. accountIds]
        };

        await _chatCollection.InsertOneAsync(chat, cancellationToken: cancellationToken);

        return chat;
    }

    public async Task<List<string>> GetAccountIdsInIndividualChatsAsync(string accountId, CancellationToken cancellationToken = default)
    {
        var chats = await _chatCollection
            .Find(Builders<Chat>.Filter.And(
                Builders<Chat>.Filter.Eq(x => x.IsIndividual, true),
                Builders<Chat>.Filter.AnyEq(x => x.AccountIds, accountId)))
            .ToListAsync(cancellationToken);

        return [.. chats.SelectMany(x => x.AccountIds!)
            .Where(x => !string.Equals(x, accountId, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)];
    }

    public Task<bool> IsAccountChatMemberAsync(string chatId, string accountId, CancellationToken cancellationToken = default)
    {
        if (!IsValidObjectId(chatId) || !IsValidObjectId(accountId))
        {
            return Task.FromResult(false);
        }

        return _chatCollection
            .Find(Builders<Chat>.Filter.And(
                Builders<Chat>.Filter.Eq(x => x.Id, chatId),
                Builders<Chat>.Filter.AnyEq(x => x.AccountIds, accountId)))
            .AnyAsync(cancellationToken);
    }

    private static bool IsValidObjectId(string? id)
    {
        return !string.IsNullOrWhiteSpace(id) && ObjectId.TryParse(id, out _);
    }
}

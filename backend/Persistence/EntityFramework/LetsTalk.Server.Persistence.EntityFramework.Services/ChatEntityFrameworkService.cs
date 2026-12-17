using AutoMapper;
using LetsTalk.Server.Domain;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using LetsTalk.Server.Persistence.AgnosticServices.Models;
using LetsTalk.Server.Persistence.EntityFramework.Repository.Abstractions;

namespace LetsTalk.Server.Persistence.EntityFramework.Services;

public class ChatEntityFrameworkService(
    IChatRepository chatRepository,
    IChatMemberRepository chatMemberRepository,
    IUnitOfWork unitOfWork,
    IMapper mapper,
    IEntityIdCodec codec) : IChatAgnosticService
{
    private readonly IChatRepository _chatRepository = chatRepository;
    private readonly IChatMemberRepository _chatMemberRepository = chatMemberRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IMapper _mapper = mapper;
    private readonly IEntityIdCodec _codec = codec;

    public async Task<List<ChatServiceModel>> GetChatsAsync(string accountId, CancellationToken cancellationToken = default)
    {
        var accountIdAsInt = _codec.Decode(EntityKind.Account, accountId);
        var chats = await _chatRepository.GetChatsByAccountIdAsync(accountIdAsInt, cancellationToken);
        var chatMetrics = await _chatRepository.GetChatMetricsAsync(accountIdAsInt, cancellationToken);

        return [.. chats.Select(chat =>
        {
            chatMetrics.TryGetValue(chat.Id!, out var metrics);
            var otherAccount = chat!.ChatMembers!.FirstOrDefault(cm => cm.AccountId != accountIdAsInt)?.Account;

            return new ChatServiceModel
            {
                Id = _codec.Encode(EntityKind.Chat, chat.Id),
                ChatName = chat.IsIndividual && otherAccount != null ? $"{otherAccount.FirstName} {otherAccount.LastName}" : chat.Name,
                PhotoUrl = chat.IsIndividual ? otherAccount?.PhotoUrl : null,
                AccountTypeId = chat.IsIndividual ? otherAccount?.AccountTypeId : null,
                Image = chat.IsIndividual && otherAccount!.Image != null ? _mapper.Map<ImageServiceModel>(otherAccount.Image) : null,
                LastMessageDate = metrics?.LastMessageDate,
                LastMessageId = metrics is null ? null : _codec.Encode(EntityKind.Message, metrics.LastMessageId),
                UnreadCount = metrics?.UnreadCount ?? 0,
                IsIndividual = chat.IsIndividual,
                AccountIds = [.. chat.ChatMembers!
                    .Where(cm => cm.AccountId != accountIdAsInt)
                    .Select(cm => _codec.Encode(EntityKind.Account, cm.AccountId))]
            };
        })];
    }

    public async Task<List<string>> GetChatMemberAccountIdsAsync(string chatId, CancellationToken cancellationToken = default)
    {
        if (!_codec.TryDecode(EntityKind.Chat, chatId, out var chatIdAsInt))
        {
            return [];
        }

        var ids = await _chatMemberRepository.GetChatMemberAccountIdsAsync(chatIdAsInt, cancellationToken);

        return [.. ids.Select(x => _codec.Encode(EntityKind.Account, x))];
    }

    public async Task<List<string>> GetAccountIdsInIndividualChatsAsync(string accountId, CancellationToken cancellationToken = default)
    {
        var ids = await _chatRepository.GetAccountIdsInIndividualChatsAsync(
            _codec.Decode(EntityKind.Account, accountId),
            cancellationToken);

        return [.. ids.Select(x => _codec.Encode(EntityKind.Account, x))];
    }

    public Task<bool> IsChatIdValidAsync(string id, CancellationToken cancellationToken = default)
    {
        return _codec.TryDecode(EntityKind.Chat, id, out var chatId)
            ? _chatRepository.IsChatIdValidAsync(chatId, cancellationToken)
            : Task.FromResult(false);
    }

    public async Task<string> CreateIndividualChatAsync(
        IEnumerable<string> accountIds,
        CancellationToken cancellationToken = default)
    {
        var accountIdsAsInt = accountIds
            .Select(accountId => _codec.Decode(EntityKind.Account, accountId))
            .ToList();

        var chat = await _chatRepository.GetIndividualChatByAccountIdsAsync(accountIdsAsInt, cancellationToken);

        if (chat == null)
        {
            chat = new Chat(accountIdsAsInt);

            await _chatRepository.CreateAsync(chat, cancellationToken);
            await _unitOfWork.SaveAsync(cancellationToken);
        }

        return _codec.Encode(EntityKind.Chat, chat.Id);
    }

    public Task<int> GetUnreadCountAsync(string chatId, string accountId, CancellationToken cancellationToken = default)
    {
        return _codec.TryDecode(EntityKind.Chat, chatId, out var chatIdAsInt)
            && _codec.TryDecode(EntityKind.Account, accountId, out var accountIdAsInt)
                ? _chatRepository.GetUnreadCountAsync(chatIdAsInt, accountIdAsInt, cancellationToken)
                : Task.FromResult(0);
    }

    public Task<bool> IsAccountChatMemberAsync(string chatId, string accountId, CancellationToken cancellationToken = default)
    {
        return _codec.TryDecode(EntityKind.Chat, chatId, out var chatIdAsInt)
            && _codec.TryDecode(EntityKind.Account, accountId, out var accountIdAsInt)
                ? _chatMemberRepository.IsAccountChatMemberAsync(chatIdAsInt, accountIdAsInt, cancellationToken)
                : Task.FromResult(false);
    }
}

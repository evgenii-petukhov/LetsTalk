using LetsTalk.Server.API.Models.Chat;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.Operations.Abstractions;

public interface IChatOperations
{
    /// <summary>The chats of the signed-in account.</summary>
    Task<List<ChatDto>> GetChatsAsync(string accountId, CancellationToken cancellationToken);

    /// <summary>Opens a chat with another account; an invalid request throws a <c>BadRequestException</c>.</summary>
    Task<ChatDtoBase?> CreateIndividualChatAsync(
        string accountId,
        CreateIndividualChatRequest request,
        CancellationToken cancellationToken);
}

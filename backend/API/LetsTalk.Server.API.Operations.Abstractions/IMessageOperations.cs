using LetsTalk.Server.API.Models.Message;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.Operations.Abstractions;

public interface IMessageOperations
{
    /// <summary>One page of the messages of a chat, newest page first; the page size is a setting.</summary>
    Task<List<MessageDto>> GetMessagesAsync(string accountId, string chatId, int page, CancellationToken cancellationToken);

    /// <summary>Sends a message from the signed-in account; an invalid request throws a <c>BadRequestException</c>.</summary>
    Task<MessageDto?> SendMessageAsync(string accountId, CreateMessageRequest request, CancellationToken cancellationToken);

    /// <summary>Marks a message and the ones before it as read by the signed-in account.</summary>
    Task MarkAsReadAsync(string accountId, string chatId, string messageId, CancellationToken cancellationToken);
}

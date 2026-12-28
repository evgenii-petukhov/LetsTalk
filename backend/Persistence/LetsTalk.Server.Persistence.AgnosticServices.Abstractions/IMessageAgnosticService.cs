using LetsTalk.Server.Persistence.AgnosticServices.Models;
using LetsTalk.Server.Persistence.Enums;

namespace LetsTalk.Server.Persistence.AgnosticServices.Abstractions;

public interface IMessageAgnosticService
{
    Task<MessageServiceModel> CreateMessageAsync(
        string senderId,
        string chatId,
        string text,
        string textHtml,
        bool emojisOnly,
        int emojiCount,
        string linkPreviewId,
        CancellationToken cancellationToken);

    Task<MessageServiceModel> CreateMessageAsync(
        string senderId,
        string chatId,
        string text,
        string textHtml,
        string imageId,
        int width,
        int height,
        ImageFormats imageFormat,
        FileStorageTypes fileStorageType,
        CancellationToken cancellationToken);

    Task<List<MessageServiceModel>> GetPagedAsync(
        string chatId,
        int pageIndex,
        int messagesPerPage,
        CancellationToken cancellationToken = default);

    Task<MessageServiceModel> SetLinkPreviewAsync(
        string messageId,
        string chatId,
        string linkPreviewId,
        CancellationToken cancellationToken = default);

    Task<MessageServiceModel> SetLinkPreviewAsync(
        string messageId,
        string chatId,
        string url,
        string title,
        string imageUrl,
        CancellationToken cancellationToken = default);

    Task MarkAsReadAsync(
        string chatId,
        string accountId,
        string messageId,
        CancellationToken cancellationToken);

    Task<MessageServiceModel> SaveImagePreviewAsync(
        string messageId,
        string chatId,
        string filename,
        ImageFormats imageFormat,
        int width,
        int height,
        FileStorageTypes fileStorageType,
        CancellationToken cancellationToken = default);

    /// <summary>The sender's account id, or <c>null</c> when <paramref name="chatId"/> has no such message (spec 008, FR-002).</summary>
    Task<string?> GetSenderIdAsync(string messageId, string chatId, CancellationToken cancellationToken = default);

    /// <summary>The message's picture preview, or <c>null</c> when it has none or there is no such message (spec 012, FR-010).</summary>
    Task<ImagePreviewServiceModel?> GetImagePreviewAsync(string messageId, string chatId, CancellationToken cancellationToken = default);
}

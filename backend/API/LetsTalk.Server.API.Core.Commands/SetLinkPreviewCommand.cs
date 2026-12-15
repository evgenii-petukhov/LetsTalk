using MediatR;

namespace LetsTalk.Server.API.Core.Commands;

public class SetLinkPreviewCommand : IRequest<Unit>
{
    /// <summary>The account of the user who posted the message with the link; the handler refuses any other.</summary>
    public string? AccountId { get; set; }

    public string? MessageId { get; set; }

    public string? ChatId { get; set; }

    public string? Url { get; set; }

    public string? Title { get; set; }

    public string? ImageUrl { get; set; }
}

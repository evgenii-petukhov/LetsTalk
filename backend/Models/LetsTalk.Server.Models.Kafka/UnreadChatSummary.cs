namespace LetsTalk.Server.Models.Kafka;

/// <summary>One chat with unread messages in the email about a missed message (spec 011, FR-004).</summary>
public record UnreadChatSummary
{
    public string? ChatName { get; init; }

    public int UnreadCount { get; init; }

    public string? SenderName { get; init; }

    public string? Text { get; init; }

    public bool HasImage { get; init; }

    public long LastMessageDate { get; init; }
}

using LetsTalk.Server.Models.Kafka;

namespace LetsTalk.Server.API.Core.Models;

/// <summary>What the email about a missed message needs, besides the message (spec 011, FR-006).</summary>
public record UnreadDigest(string RecipientEmail, List<UnreadChatSummary> Chats);

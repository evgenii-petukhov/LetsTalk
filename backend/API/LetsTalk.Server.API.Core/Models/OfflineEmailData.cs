namespace LetsTalk.Server.API.Core.Models;

/// <summary>What the email about a missed message needs, besides the message itself (spec 011, FR-006).</summary>
public record OfflineEmailData(string RecipientEmail, string SenderName);

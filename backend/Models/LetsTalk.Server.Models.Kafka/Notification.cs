using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.Models.Kafka;

public class Notification
{
    public string? RecipientId { get; set; }

    public MessageDto? Message { get; set; }

    public LinkPreviewDto? LinkPreview { get; set; }

    public ImagePreviewDto? ImagePreview { get; set; }

    public IncomingCallRequest? IncomingCall { get; set; }

    public EstablishConnectionRequest? EstablishConnection { get; set; }

    // The next two are for the email to a recipient who is not connected; they never reach clients (spec 011, FR-006)
    public string? RecipientEmail { get; set; }

    public List<UnreadChatSummary>? UnreadChats { get; set; }
}

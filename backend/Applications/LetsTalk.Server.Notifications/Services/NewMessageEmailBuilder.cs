using System.Globalization;
using System.Text;
using LetsTalk.Server.Email;

namespace LetsTalk.Server.Notifications.Services;

/// <summary>
/// Builds the email about a message that the recipient has not seen (spec 011, FR-004).
/// - The text is the raw text of the message, never the generated HTML (it is not escaped).
/// - The HTML part escapes everything it shows, and a URL in the text stays plain text: the only link is the one to the app.
/// </summary>
public static class NewMessageEmailBuilder
{
    private const int MaxTextElements = 300;
    private const string Ellipsis = "…";
    private const string UnknownSender = "Someone";

    private static readonly CompositeFormat MessageSubject = CompositeFormat.Parse(Localization.MissedMessageSubject);
    private static readonly CompositeFormat PictureSubject = CompositeFormat.Parse(Localization.MissedPictureSubject);
    private static readonly CompositeFormat MessageHeadline = CompositeFormat.Parse(Localization.MissedMessageHeadline);
    private static readonly CompositeFormat PictureHeadline = CompositeFormat.Parse(Localization.MissedPictureHeadline);
    private static readonly CompositeFormat TextHtml = CompositeFormat.Parse(Localization.MissedMessageTextHtml);
    private static readonly CompositeFormat NoteHtml = CompositeFormat.Parse(Localization.MissedMessageNoteHtml);
    private static readonly CompositeFormat Html = CompositeFormat.Parse(Localization.MissedMessageHtml);
    private static readonly CompositeFormat PlainText = CompositeFormat.Parse(Localization.MissedMessagePlainText);
    private static readonly CompositeFormat OpenHtml = CompositeFormat.Parse(Localization.MissedMessageOpenHtml);
    private static readonly CompositeFormat OpenPlainText = CompositeFormat.Parse(Localization.MissedMessageOpenPlainText);

    public static EmailMessage Build(string address, string? senderName, string? text, bool hasImage, string? appUrl)
    {
        var name = CleanName(senderName);
        var shown = Shorten(text);
        var pictureOnly = hasImage && shown is null;

        var plainBody = new StringBuilder();
        var htmlBody = new StringBuilder();
        if (shown is not null)
        {
            plainBody.Append(shown).Append("\n\n");
            htmlBody.Append(Format(TextHtml, Escape(shown).Replace("\n", "<br>", StringComparison.Ordinal)));
        }

        if (hasImage && shown is not null)
        {
            plainBody.Append(Localization.MissedMessageIncludesPicture).Append("\n\n");
            htmlBody.Append(Format(NoteHtml, Escape(Localization.MissedMessageIncludesPicture)));
        }

        var headline = pictureOnly ? PictureHeadline : MessageHeadline;
        var link = ToLink(appUrl);

        return new EmailMessage(
            address,
            Format(pictureOnly ? PictureSubject : MessageSubject, name),
            Normalize(Format(
                PlainText,
                Format(headline, name),
                plainBody.ToString(),
                link is null ? Localization.MissedMessageOpenPlainTextNoLink : Format(OpenPlainText, link))),
            Normalize(Format(
                Html,
                Format(headline, Escape(name)),
                htmlBody.ToString(),
                link is null ? Localization.MissedMessageOpenHtmlNoLink : Format(OpenHtml, Escape(link)))));
    }

    // The one link of the email comes from the settings; a value that is not an http or https address is left out
    private static string? ToLink(string? appUrl) =>
        Uri.TryCreate(appUrl, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? uri.AbsoluteUri
            : null;

    // Control characters would let a name end the subject line and start a header of its own
    private static string CleanName(string? name)
    {
        var cleaned = string.Concat((name ?? string.Empty).Where(c => !char.IsControl(c))).Trim();

        return cleaned.Length == 0 ? UnknownSender : cleaned;
    }

    // Cut by text element, so that an emoji (two or more code units) is never split
    private static string? Shorten(string? text)
    {
        var trimmed = Normalize(text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        var info = new StringInfo(trimmed);

        return info.LengthInTextElements > MaxTextElements
            ? info.SubstringByTextElements(0, MaxTextElements) + Ellipsis
            : trimmed;
    }

    private static string Normalize(string value) => value.ReplaceLineEndings("\n");

    // Only these five characters matter in HTML; HtmlEncode would also turn every emoji into a numeric entity
    private static string Escape(string value) => value
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal)
        .Replace("'", "&#39;", StringComparison.Ordinal);

    private static string Format(CompositeFormat format, params object[] arguments) =>
        string.Format(CultureInfo.InvariantCulture, format, arguments);
}

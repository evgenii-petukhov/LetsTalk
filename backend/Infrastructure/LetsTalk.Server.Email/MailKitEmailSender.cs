using LetsTalk.Server.Configuration.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace LetsTalk.Server.Email;

public class MailKitEmailSender(IOptions<EmailSettings> options) : IEmailSender
{
    private readonly EmailSettings _settings = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        using var mimeMessage = BuildMessage(message, _settings);

        // A connection per attempt keeps the sender free of state, so a retry never reuses a broken one
        using var mailClient = new SmtpClient();
        await mailClient.ConnectAsync(_settings.Server!, _settings.Port, SecureSocketOptions.StartTls, cancellationToken);
        await mailClient.AuthenticateAsync(_settings.UserName!, _settings.Password!, cancellationToken);
        await mailClient.SendAsync(mimeMessage, cancellationToken);
        await mailClient.DisconnectAsync(true, cancellationToken);
    }

    public static MimeMessage BuildMessage(EmailMessage message, EmailSettings settings)
    {
        var bodyBuilder = new BodyBuilder
        {
            TextBody = message.PlainText,
            HtmlBody = message.Html
        };

        var mimeMessage = new MimeMessage
        {
            Subject = message.Subject,
            Body = bodyBuilder.ToMessageBody()
        };

        mimeMessage.From.Add(new MailboxAddress(settings.SenderName, settings.SenderEmail!));
        mimeMessage.To.Add(new MailboxAddress(null as string, message.Address));
        return mimeMessage;
    }
}

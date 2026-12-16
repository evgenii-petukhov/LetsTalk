namespace LetsTalk.Server.Email;

public interface IEmailSender
{
    /// <summary>One attempt to hand the email to the mail server; a failure is thrown.</summary>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using MimeKit;

namespace LetsTalk.Server.Email.Tests;

[TestFixture]
public class MailKitEmailSenderTests
{
    private const string SenderEmail = "noreply@example.com";
    private const string SenderName = "LetsTalk";
    private const string Address = "reader@example.com";
    private const string Subject = "Your sign-in code";
    private const string PlainText = "the code is 123456";
    private const string Html = "<p>the code is 123456</p>";

    [Test]
    public void BuildMessage_ShouldSetTheSenderTheRecipientAndTheSubject()
    {
        // Act
        using var message = MailKitEmailSender.BuildMessage(Email(), Settings());

        // Assert
        var from = message.From.Mailboxes.Single();
        from.Address.Should().Be(SenderEmail);
        from.Name.Should().Be(SenderName);
        message.To.Mailboxes.Single().Address.Should().Be(Address);
        message.Subject.Should().Be(Subject);
    }

    [Test]
    public void BuildMessage_ShouldCarryBothTheTextAndTheHtmlBody()
    {
        // Act
        using var message = MailKitEmailSender.BuildMessage(Email(), Settings());

        // Assert
        message.TextBody.Should().Be(PlainText);
        message.HtmlBody.Should().Be(Html);
    }

    private static EmailMessage Email() => new(Address, Subject, PlainText, Html);

    private static EmailSettings Settings() => new() { SenderEmail = SenderEmail, SenderName = SenderName };
}

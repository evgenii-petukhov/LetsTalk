namespace LetsTalk.Server.Email;

/// <summary>One email to send: the address, the subject and both bodies.</summary>
public record EmailMessage(string Address, string Subject, string PlainText, string Html);

namespace LetsTalk.Server.Persistence.AgnosticServices.Abstractions;

public interface IAccountIdFormat
{
    /// <summary>Whether <paramref name="accountId"/> has the form this database gives out; it does not look it up.</summary>
    bool IsValid(string? accountId);
}

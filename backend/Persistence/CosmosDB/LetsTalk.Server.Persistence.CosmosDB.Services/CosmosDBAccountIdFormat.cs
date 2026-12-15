using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;

namespace LetsTalk.Server.Persistence.CosmosDB.Services;

public sealed class CosmosDBAccountIdFormat : IAccountIdFormat
{
    public bool IsValid(string? accountId) => Guid.TryParse(accountId, out _);
}

using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using MongoDB.Bson;

namespace LetsTalk.Server.Persistence.MongoDB.Services;

public sealed class MongoDBAccountIdFormat : IAccountIdFormat
{
    public bool IsValid(string? accountId) => ObjectId.TryParse(accountId, out _);
}

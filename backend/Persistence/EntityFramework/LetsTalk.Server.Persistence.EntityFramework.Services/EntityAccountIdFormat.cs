using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;

namespace LetsTalk.Server.Persistence.EntityFramework.Services;

public sealed class EntityAccountIdFormat(IEntityIdCodec codec) : IAccountIdFormat
{
    public bool IsValid(string? accountId) => codec.TryDecode(EntityKind.Account, accountId, out _);
}

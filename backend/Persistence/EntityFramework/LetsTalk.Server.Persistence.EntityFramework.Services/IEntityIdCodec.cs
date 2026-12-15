namespace LetsTalk.Server.Persistence.EntityFramework.Services;

public interface IEntityIdCodec
{
    /// <summary>The id that leaves the database layer for the stored number <paramref name="id"/>.</summary>
    string Encode(EntityKind kind, int id);

    /// <summary>The stored number, or <c>false</c> when <paramref name="value"/> was not issued for this kind.</summary>
    bool TryDecode(EntityKind kind, string? value, out int id);

    /// <summary>As <see cref="TryDecode"/>, for a value that has been checked before.</summary>
    int Decode(EntityKind kind, string value);
}

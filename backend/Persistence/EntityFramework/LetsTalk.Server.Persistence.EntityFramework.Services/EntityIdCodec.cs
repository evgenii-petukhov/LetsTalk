using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using LetsTalk.Server.Configuration.Models;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.Persistence.EntityFramework.Services;

/// <summary>
/// An id is one AES-256 block, written as a GUID: version, kind, number and zeros, encrypted with the configured secret
/// (spec 008, FR-007). The same row always gets the same id, and nothing is stored.
/// - ECB mode on purpose (there is exactly one block, and equal rows must give equal ids).
/// - Only the lower-case form is read (other spellings would be different cache keys for one row, FR-008).
/// </summary>
public sealed class EntityIdCodec(IOptions<EntityIdSettings> options) : IEntityIdCodec
{
    private const byte Version = 1;
    private const int BlockSize = 16;
    private const int KindOffset = 1;
    private const int NumberOffset = 2;
    private const int PaddingOffset = 6;
    private const string GuidFormat = "D";

    private readonly byte[] _key = SHA256.HashData(Encoding.UTF8.GetBytes(options.Value.Key!));

    public string Encode(EntityKind kind, int id)
    {
        Span<byte> block = stackalloc byte[BlockSize];
        block.Clear();
        block[0] = Version;
        block[KindOffset] = (byte)kind;
        BinaryPrimitives.WriteInt32BigEndian(block[NumberOffset..], id);

        using var aes = CreateAes();
        return new Guid(aes.EncryptEcb(block, PaddingMode.None), bigEndian: true).ToString(GuidFormat);
    }

    public bool TryDecode(EntityKind kind, string? value, out int id)
    {
        id = 0;
        if (!Guid.TryParseExact(value, GuidFormat, out var guid)
            || !string.Equals(value, guid.ToString(GuidFormat), StringComparison.Ordinal))
        {
            return false;
        }

        using var aes = CreateAes();
        var block = aes.DecryptEcb(guid.ToByteArray(bigEndian: true), PaddingMode.None);
        var number = BinaryPrimitives.ReadInt32BigEndian(block.AsSpan(NumberOffset));

        if (block[0] != Version
            || block[KindOffset] != (byte)kind
            || block.AsSpan(PaddingOffset).ContainsAnyExcept((byte)0)
            || number < 1)
        {
            return false;
        }

        id = number;
        return true;
    }

    public int Decode(EntityKind kind, string value)
    {
        return TryDecode(kind, value, out var id)
            ? id
            : throw new FormatException($"The value is not a {kind} id");
    }

    // One instance per call: Aes is not safe for parallel use
    private Aes CreateAes()
    {
        var aes = Aes.Create();
        aes.Key = _key;
        return aes;
    }
}

using LetsTalk.Server.Configuration.Models;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.Persistence.EntityFramework.Services.Tests;

/// <summary>The real codec under a test secret, so a service that reads or writes a bare number fails its tests.</summary>
internal static class TestIds
{
    public const string Secret = "unit-test-secret-of-at-least-32-characters";

    public static readonly EntityIdCodec Codec = new(Options.Create(new EntityIdSettings { Key = Secret }));

    public static string Account(int id) => Codec.Encode(EntityKind.Account, id);

    public static string Chat(int id) => Codec.Encode(EntityKind.Chat, id);

    public static string Message(int id) => Codec.Encode(EntityKind.Message, id);

    public static string LinkPreview(int id) => Codec.Encode(EntityKind.LinkPreview, id);
}

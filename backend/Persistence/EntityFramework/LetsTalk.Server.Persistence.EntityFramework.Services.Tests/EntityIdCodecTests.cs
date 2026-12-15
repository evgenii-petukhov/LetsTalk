using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.Persistence.EntityFramework.Services.Tests;

[TestFixture]
public class EntityIdCodecTests
{
    private const int Id = 123;
    private const string OtherSecret = "another-test-secret-of-at-least-32-characters";

    // Computed from the layout in the plan of spec 008, not with the codec: a change of it would change every address
    private const string KnownAccountId = "dfa18015-855f-45e0-7c6f-75ef8c498776";
    private const string KnownChatId = "a4b828ad-a9e1-091c-85ac-e9b5d895e5a0";

    private static readonly EntityIdCodec Codec = TestIds.Codec;

    [Test]
    public void Encode_WhenInputIsKnown_ShouldGiveTheKnownValue()
    {
        Codec.Encode(EntityKind.Account, Id).Should().Be(KnownAccountId);
        Codec.Encode(EntityKind.Chat, 44).Should().Be(KnownChatId);
    }

    [TestCase(1)]
    [TestCase(123)]
    [TestCase(int.MaxValue)]
    public void TryDecode_WhenValueWasEncoded_ShouldReturnTheNumber(int id)
    {
        foreach (var kind in Enum.GetValues<EntityKind>())
        {
            var value = Codec.Encode(kind, id);

            Guid.TryParseExact(value, "D", out _).Should().BeTrue();
            Codec.TryDecode(kind, value, out var decoded).Should().BeTrue();
            decoded.Should().Be(id);
        }
    }

    [Test]
    public void Encode_WhenKindsDiffer_ShouldGiveDifferentValuesThatDoNotDecodeAsEachOther()
    {
        var values = Enum.GetValues<EntityKind>().Select(kind => Codec.Encode(kind, Id)).ToList();

        values.Should().OnlyHaveUniqueItems();
        Codec.TryDecode(EntityKind.Chat, Codec.Encode(EntityKind.Account, Id), out _).Should().BeFalse();
    }

    [Test]
    public void TryDecode_WhenSecretIsDifferent_ShouldFail()
    {
        var other = new EntityIdCodec(Options.Create(new EntityIdSettings { Key = OtherSecret }));

        other.TryDecode(EntityKind.Account, KnownAccountId, out _).Should().BeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("44")]
    [TestCase("abc")]
    [TestCase("00000000-0000-0000-0000-000000000000")]
    [TestCase("8f14e45f-ceea-467f-9a0c-1d2e3f4a5b6c")]
    [TestCase("DFA18015-855F-45E0-7C6F-75EF8C498776")]
    [TestCase("{dfa18015-855f-45e0-7c6f-75ef8c498776}")]
    [TestCase("dfa18015855f45e07c6f75ef8c498776")]
    [TestCase(" dfa18015-855f-45e0-7c6f-75ef8c498776")]
    public void TryDecode_WhenValueIsNotTheIssuedForm_ShouldFail(string? value)
    {
        Codec.TryDecode(EntityKind.Account, value, out var id).Should().BeFalse();
        id.Should().Be(0);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void TryDecode_WhenNumberIsNotPositive_ShouldFail(int number)
    {
        Codec.TryDecode(EntityKind.Account, Codec.Encode(EntityKind.Account, number), out _).Should().BeFalse();
    }

    [Test]
    public void Decode_WhenValueIsNotTheIssuedForm_ShouldThrowFormatException()
    {
        var act = () => Codec.Decode(EntityKind.Account, "44");

        act.Should().Throw<FormatException>();
    }

    [Test]
    public void Codec_WhenUsedInParallel_ShouldStayCorrect()
    {
        Parallel.For(1, 2000, id => Codec.Decode(EntityKind.Message, Codec.Encode(EntityKind.Message, id)).Should().Be(id));
    }

    [Test]
    public void IsValid_ShouldAcceptOnlyAnAccountIdOfTheIssuedForm()
    {
        var format = new EntityAccountIdFormat(Codec);

        format.IsValid(TestIds.Account(Id)).Should().BeTrue();
        format.IsValid("123").Should().BeFalse();
        format.IsValid(TestIds.Chat(Id)).Should().BeFalse();
        format.IsValid(null).Should().BeFalse();
    }
}

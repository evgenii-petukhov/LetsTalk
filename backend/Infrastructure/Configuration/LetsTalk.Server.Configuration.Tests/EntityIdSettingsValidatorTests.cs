using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Configuration.Validation;

namespace LetsTalk.Server.Configuration.Tests;

[TestFixture]
public class EntityIdSettingsValidatorTests
{
    private const string KeyName = "EntityIds:Key";

    private readonly EntityIdSettingsValidator _validator = new();

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("only-31-characters-long-secret!")]
    public void Validate_WhenKeyIsMissingOrShort_ShouldFailAndNameTheKeyWithoutItsValue(string? key)
    {
        var result = _validator.Validate(null, new EntityIdSettings { Key = key });

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain(KeyName);
        if (!string.IsNullOrWhiteSpace(key))
        {
            result.FailureMessage.Should().NotContain(key);
        }
    }

    [Test]
    public void Validate_WhenKeyHasThirtyTwoCharacters_ShouldSucceed()
    {
        var result = _validator.Validate(null, new EntityIdSettings { Key = new string('k', 32) });

        result.Succeeded.Should().BeTrue();
    }
}

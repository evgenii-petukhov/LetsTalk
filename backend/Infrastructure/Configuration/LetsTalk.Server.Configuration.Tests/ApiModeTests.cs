using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Configuration.Validation;
using Microsoft.Extensions.Configuration;

namespace LetsTalk.Server.Configuration.Tests;

[TestFixture]
public class ApiModeTests
{
    private const string ApiModeKey = "Features:ApiMode";

    [TestCase(null, false)]
    [TestCase("rest", false)]
    [TestCase("REST", false)]
    [TestCase("graphql", true)]
    [TestCase("GraphQL", true)]
    public void IsGraphQL_WhenModeIsRead_ShouldIgnoreCaseAndDefaultToRest(string? mode, bool expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [ApiModeKey] = mode })
            .Build();

        ApiModes.IsGraphQL(configuration).Should().Be(expected);
    }

    [Test]
    public void FeaturesSettings_WhenNothingIsConfigured_ShouldBeInRestMode()
    {
        new FeaturesSettings().ApiMode.Should().Be(ApiModes.Rest);
    }

    [TestCase("rest")]
    [TestCase("Rest")]
    [TestCase("graphql")]
    [TestCase("GRAPHQL")]
    public void Validate_WhenModeIsKnown_ShouldSucceed(string mode)
    {
        var result = new FeaturesSettingsValidator().Validate(null, new FeaturesSettings { ApiMode = mode });

        result.Succeeded.Should().BeTrue();
    }

    [TestCase("")]
    [TestCase("  ")]
    [TestCase("both")]
    [TestCase("graphq")]
    [TestCase("1")]
    public void Validate_WhenModeIsUnknown_ShouldFailAndNameTheKey(string mode)
    {
        var result = new FeaturesSettingsValidator().Validate(null, new FeaturesSettings { ApiMode = mode });

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain(ApiModeKey);
    }
}

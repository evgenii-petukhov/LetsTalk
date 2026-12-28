using System.Text;
using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Configuration.Validation;
using Microsoft.Extensions.Configuration;

namespace LetsTalk.Server.Configuration.Tests;

[TestFixture]
public class ConsumerRetrySettingsTests
{
    private const string Key = "Resilience:Consumer:IntervalsInSeconds";

    private static readonly int[] ShippedDefault = [1, 5, 15];

    [Test]
    public void GetIntervals_WhenNothingIsConfigured_ShouldReturnTheDefault()
    {
        Bind("{}").GetIntervals().Should().Equal(ShippedDefault.Select(x => TimeSpan.FromSeconds(x)));
    }

    [Test]
    public void GetIntervals_WhenTheListIsConfigured_ShouldReplaceTheDefault()
    {
        // The binder adds configured items to an array that has a value already, so the default is not one
        var settings = Bind("""{ "Resilience": { "Consumer": { "IntervalsInSeconds": [2, 3] } } }""");

        settings.GetIntervals().Should().Equal(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3));
    }

    [Test]
    public void GetIntervals_WhenTheListIsEmpty_ShouldReturnNoRetries()
    {
        var settings = Bind("""{ "Resilience": { "Consumer": { "IntervalsInSeconds": [] } } }""");

        settings.GetIntervals().Should().BeEmpty();
    }

    [TestCase(new int[0])]
    [TestCase(new[] { 1, 5, 15 })]
    [TestCase(new[] { 30, 30 })]
    public void Validate_WhenTheListIsAllowed_ShouldSucceed(int[] intervals)
    {
        Validate(intervals).Succeeded.Should().BeTrue();
    }

    [TestCase(new[] { 0 })]
    [TestCase(new[] { 1, -1 })]
    [TestCase(new[] { 30, 31 })]
    [TestCase(new[] { int.MaxValue, int.MaxValue })]
    public void Validate_WhenAWaitIsNotPositiveOrTheTotalIsTooLong_ShouldFailNamingTheKey(int[] intervals)
    {
        var result = Validate(intervals);

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain(Key);
    }

    private static Microsoft.Extensions.Options.ValidateOptionsResult Validate(int[] intervals)
    {
        return new ConsumerRetrySettingsValidator().Validate(null, new ConsumerRetrySettings { IntervalsInSeconds = intervals });
    }

    private static ConsumerRetrySettings Bind(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var settings = new ConsumerRetrySettings();
        new ConfigurationBuilder().AddJsonStream(stream).Build().GetSection("Resilience:Consumer").Bind(settings);
        return settings;
    }
}

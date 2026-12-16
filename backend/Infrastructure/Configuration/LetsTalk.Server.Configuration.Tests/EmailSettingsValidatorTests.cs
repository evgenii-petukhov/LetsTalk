using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Configuration.Validation;

namespace LetsTalk.Server.Configuration.Tests;

[TestFixture]
public class EmailSettingsValidatorTests
{
    private const string Secret = "not-a-real-secret";

    [Test]
    public void Validate_WhenEverythingIsSet_ShouldSucceed()
    {
        new EmailSettingsValidator().Validate(null, ValidEmail()).Succeeded.Should().BeTrue();
    }

    [Test]
    public void New_ShouldHaveTheDefaultsOfTheRetryAndQueueSettings()
    {
        var settings = new EmailSettings();

        settings.MaxAttempts.Should().Be(3);
        settings.RetryDelay.Should().Be(TimeSpan.FromSeconds(5));
        settings.QueueCapacity.Should().Be(1000);
    }

    [Test]
    public void Validate_WhenNothingIsSet_ShouldListTheFiveRequiredTextsAndThePort()
    {
        new EmailSettingsValidator().Validate(null, new EmailSettings()).Failures.Should().HaveCount(6);
    }

    [TestCase(nameof(EmailSettings.SenderEmail))]
    [TestCase(nameof(EmailSettings.SenderName))]
    [TestCase(nameof(EmailSettings.Server))]
    [TestCase(nameof(EmailSettings.UserName))]
    [TestCase(nameof(EmailSettings.Password))]
    public void Validate_WhenOneTextIsEmpty_ShouldFailAndNameOnlyThatKey(string property)
    {
        // Arrange
        var settings = ValidEmail();
        typeof(EmailSettings).GetProperty(property)!.SetValue(settings, "");

        // Act
        var result = new EmailSettingsValidator().Validate(null, settings);

        // Assert
        result.Failures.Should().ContainSingle().Which.Should().Be($"Email:{property} must be set.");
    }

    [TestCase(1)]
    [TestCase(587)]
    [TestCase(65535)]
    public void Validate_WhenPortIsInsideTheRange_ShouldSucceed(int port)
    {
        var settings = ValidEmail();
        settings.Port = port;

        new EmailSettingsValidator().Validate(null, settings).Succeeded.Should().BeTrue();
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(65536)]
    public void Validate_WhenPortIsOutsideTheRange_ShouldFail(int port)
    {
        var settings = ValidEmail();
        settings.Port = port;

        var result = new EmailSettingsValidator().Validate(null, settings);

        result.Failures.Should().ContainSingle().Which.Should().Contain("Email:Port must be between 1 and 65535");
    }

    [TestCase(1)]
    [TestCase(10)]
    public void Validate_WhenMaxAttemptsIsInsideTheRange_ShouldSucceed(int attempts)
    {
        var settings = ValidEmail();
        settings.MaxAttempts = attempts;

        new EmailSettingsValidator().Validate(null, settings).Succeeded.Should().BeTrue();
    }

    [TestCase(0)]
    [TestCase(11)]
    public void Validate_WhenMaxAttemptsIsOutsideTheRange_ShouldFailAndNameTheKey(int attempts)
    {
        var settings = ValidEmail();
        settings.MaxAttempts = attempts;

        var result = new EmailSettingsValidator().Validate(null, settings);

        result.Failures.Should().ContainSingle().Which.Should().Contain("Email:MaxAttempts must be between 1 and 10");
    }

    [TestCase("00:00:00")]
    [TestCase("00:05:00")]
    public void Validate_WhenRetryDelayIsInsideTheRange_ShouldSucceed(string delay)
    {
        var settings = ValidEmail();
        settings.RetryDelay = TimeSpan.Parse(delay, System.Globalization.CultureInfo.InvariantCulture);

        new EmailSettingsValidator().Validate(null, settings).Succeeded.Should().BeTrue();
    }

    [TestCase("-00:00:01")]
    [TestCase("00:05:01")]
    public void Validate_WhenRetryDelayIsOutsideTheRange_ShouldFailAndNameTheKey(string delay)
    {
        var settings = ValidEmail();
        settings.RetryDelay = TimeSpan.Parse(delay, System.Globalization.CultureInfo.InvariantCulture);

        var result = new EmailSettingsValidator().Validate(null, settings);

        result.Failures.Should().ContainSingle().Which.Should().Contain("Email:RetryDelay must be between");
    }

    [TestCase(1)]
    [TestCase(100000)]
    public void Validate_WhenQueueCapacityIsInsideTheRange_ShouldSucceed(int capacity)
    {
        var settings = ValidEmail();
        settings.QueueCapacity = capacity;

        new EmailSettingsValidator().Validate(null, settings).Succeeded.Should().BeTrue();
    }

    [TestCase(0)]
    [TestCase(100001)]
    public void Validate_WhenQueueCapacityIsOutsideTheRange_ShouldFailAndNameTheKey(int capacity)
    {
        var settings = ValidEmail();
        settings.QueueCapacity = capacity;

        var result = new EmailSettingsValidator().Validate(null, settings);

        result.Failures.Should().ContainSingle().Which.Should().Contain("Email:QueueCapacity must be between 1 and 100000");
    }

    private static EmailSettings ValidEmail() => new()
    {
        SenderEmail = "a@example.com",
        SenderName = "Sender",
        Server = "smtp.example.com",
        Port = 587,
        UserName = "user",
        Password = Secret
    };
}

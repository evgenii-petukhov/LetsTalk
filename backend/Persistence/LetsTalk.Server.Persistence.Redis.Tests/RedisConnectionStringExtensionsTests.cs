using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace LetsTalk.Server.Persistence.Redis.Tests;

[TestFixture]
public class RedisConnectionStringExtensionsTests
{
    private const string ConnectionString = "localhost:6379,ssl=true";
    private const string ConnectionStringWithPassword = ConnectionString + ",password=old";
    private const string ConnectionStringKey = "ConnectionStrings:Redis";
    private const string PasswordKey = "Redis:Password";

    [Test]
    public void GetRedisConfigurationOptions_WhenPasswordIsNotConfigured_ShouldLeaveThePasswordEmpty()
    {
        // Arrange
        var configuration = Build(new() { [ConnectionStringKey] = ConnectionString });

        // Act
        var result = configuration.GetRedisConfigurationOptions();

        // Assert
        result.Password.Should().BeNull();
        result.Ssl.Should().BeTrue();
        result.EndPoints.Should().ContainSingle();
    }

    [Test]
    public void GetRedisConfigurationOptions_WhenPasswordIsEmpty_ShouldKeepThePasswordFromTheConnectionString()
    {
        // Arrange
        var configuration = Build(new()
        {
            [ConnectionStringKey] = ConnectionStringWithPassword,
            [PasswordKey] = ""
        });

        // Act
        var result = configuration.GetRedisConfigurationOptions();

        // Assert
        result.Password.Should().Be("old");
    }

    [Test]
    public void GetRedisConfigurationOptions_WhenPasswordIsConfigured_ShouldAddItToTheOptions()
    {
        // Arrange
        var configuration = Build(new()
        {
            [ConnectionStringKey] = ConnectionString,
            [PasswordKey] = "secret"
        });

        // Act
        var result = configuration.GetRedisConfigurationOptions();

        // Assert
        result.Password.Should().Be("secret");
        result.Ssl.Should().BeTrue();
        result.EndPoints.Should().ContainSingle();
    }

    [Test]
    public void GetRedisConfigurationOptions_WhenBothPasswordsExist_ShouldPreferTheConfiguredPassword()
    {
        // Arrange
        var configuration = Build(new()
        {
            [ConnectionStringKey] = ConnectionStringWithPassword,
            [PasswordKey] = "new"
        });

        // Act
        var result = configuration.GetRedisConfigurationOptions();

        // Assert
        result.Password.Should().Be("new");
    }

    [Test]
    public void GetRedisConfigurationOptions_WhenPasswordContainsSeparators_ShouldKeepItIntact()
    {
        // Arrange
        const string password = "a,b=c\"d'e";
        var configuration = Build(new()
        {
            [ConnectionStringKey] = ConnectionString,
            [PasswordKey] = password
        });

        // Act
        var result = configuration.GetRedisConfigurationOptions();

        // Assert
        result.Password.Should().Be(password);
        result.Ssl.Should().BeTrue();
    }

    private static IConfiguration Build(Dictionary<string, string?> values)
    {
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
}

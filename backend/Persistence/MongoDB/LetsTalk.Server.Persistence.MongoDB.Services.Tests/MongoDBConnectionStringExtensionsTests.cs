using FluentAssertions;
using LetsTalk.Server.Persistence.MongoDB.Repository;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace LetsTalk.Server.Persistence.MongoDB.Services.Tests;

[TestFixture]
public class MongoDBConnectionStringExtensionsTests
{
    private const string ConnectionString = "mongodb://localhost:27017/letstalk?authSource=admin";
    private const string ConnectionStringWithUserName = "mongodb://olduser@localhost:27017";
    private const string ConnectionStringWithCredentials = "mongodb://olduser:oldpassword@localhost:27017";
    private const string ConnectionStringKey = "ConnectionStrings:MongoDB";
    private const string UserNameKey = "MongoDB:UserName";
    private const string PasswordKey = "MongoDB:Password";
    private const string UserName = "letstalk";
    private const string Password = "secret";
    private const string SpecialCharacters = "a@b:c/d?e#f%g h";

    [Test]
    public void GetMongoDBConnectionString_WhenNothingIsConfigured_ShouldReturnConnectionStringUnchanged()
    {
        // Arrange
        var configuration = Build(ConnectionString);

        // Act
        var result = configuration.GetMongoDBConnectionString();

        // Assert
        result.Should().Be(ConnectionString);
    }

    [Test]
    public void GetMongoDBConnectionString_WhenSettingsAreEmpty_ShouldKeepTheCredentialsFromTheConnectionString()
    {
        // Arrange
        var configuration = Build(ConnectionStringWithCredentials, "", "");

        // Act
        var result = configuration.GetMongoDBConnectionString();

        // Assert
        result.Should().Be(ConnectionStringWithCredentials);
    }

    [Test]
    public void GetMongoDBConnectionString_WhenBothAreConfigured_ShouldAddThemAndKeepTheOtherParts()
    {
        // Arrange
        var configuration = Build(ConnectionString, UserName, Password);

        // Act
        var result = new MongoUrl(configuration.GetMongoDBConnectionString());

        // Assert
        result.Username.Should().Be(UserName);
        result.Password.Should().Be(Password);
        result.DatabaseName.Should().Be("letstalk");
        result.AuthenticationSource.Should().Be("admin");
        result.Server.Should().Be(new MongoServerAddress("localhost", 27017));
    }

    [Test]
    public void GetMongoDBConnectionString_WhenCredentialsExistInBoth_ShouldPreferTheConfiguredOnes()
    {
        // Arrange
        var configuration = Build(ConnectionStringWithCredentials, UserName, Password);

        // Act
        var result = new MongoUrl(configuration.GetMongoDBConnectionString());

        // Assert
        result.Username.Should().Be(UserName);
        result.Password.Should().Be(Password);
    }

    [Test]
    public void GetMongoDBConnectionString_WhenOnlyPasswordIsConfigured_ShouldUseTheUserNameFromTheConnectionString()
    {
        // Arrange
        var configuration = Build(ConnectionStringWithUserName, password: Password);

        // Act
        var result = new MongoUrl(configuration.GetMongoDBConnectionString());

        // Assert
        result.Username.Should().Be("olduser");
        result.Password.Should().Be(Password);
    }

    [Test]
    public void GetMongoDBConnectionString_WhenOnlyUserNameIsConfigured_ShouldAddItWithoutPassword()
    {
        // Arrange
        var configuration = Build(ConnectionString, UserName);

        // Act
        var result = new MongoUrl(configuration.GetMongoDBConnectionString());

        // Assert
        result.Username.Should().Be(UserName);
        result.Password.Should().BeNull();
    }

    [Test]
    public void GetMongoDBConnectionString_WhenValuesContainSeparators_ShouldKeepThemIntact()
    {
        // Arrange
        var configuration = Build(ConnectionString, SpecialCharacters, SpecialCharacters);

        // Act
        var result = new MongoUrl(configuration.GetMongoDBConnectionString());

        // Assert
        result.Username.Should().Be(SpecialCharacters);
        result.Password.Should().Be(SpecialCharacters);
        result.DatabaseName.Should().Be("letstalk");
    }

    [Test]
    public void GetMongoDBConnectionString_WhenSchemeIsSrv_ShouldKeepIt()
    {
        // Arrange
        var configuration = Build("mongodb+srv://cluster.example.net", UserName, Password);

        // Act
        var result = configuration.GetMongoDBConnectionString();

        // Assert
        result.Should().StartWith($"mongodb+srv://{UserName}:{Password}@cluster.example.net");
    }

    [Test]
    public void GetMongoDBConnectionString_WhenPasswordHasNoUserName_ShouldThrow()
    {
        // Arrange
        var configuration = Build(ConnectionString, password: Password);

        // Act
        var act = () => configuration.GetMongoDBConnectionString();

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{UserNameKey}*");
    }

    private static IConfiguration Build(string connectionString, string? userName = null, string? password = null)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [ConnectionStringKey] = connectionString,
                [UserNameKey] = userName,
                [PasswordKey] = password
            })
            .Build();
    }
}

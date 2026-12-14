using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Configuration.Services;
using LetsTalk.Server.Persistence.Enums;
using Microsoft.Extensions.Options;
using Moq;

namespace LetsTalk.Server.Configuration.Tests;

[TestFixture]
public class FeaturesSettingsServiceTests
{
    private Mock<IOptions<FeaturesSettings>> _optionsMock;
    private FeaturesSettingsService _service;

    [SetUp]
    public void SetUp()
    {
        _optionsMock = new Mock<IOptions<FeaturesSettings>>();
    }

    [Test]
    [TestCase("local", FileStorageTypes.Local)]
    [TestCase("aws", FileStorageTypes.AmazonS3)]
    public void GetFileStorageType_When_KnownValue_ShouldReturnCorrectType(string fileStorage, FileStorageTypes expected)
    {
        // Arrange
        var settings = new FeaturesSettings { FileStorage = fileStorage };
        _optionsMock.Setup(x => x.Value).Returns(settings);
        _service = new FeaturesSettingsService(_optionsMock.Object);

        // Act
        var result = _service.GetFileStorageType();

        // Assert
        result.Should().Be(expected);
    }

    [Test]
    [TestCase(null)]
    [TestCase("")]
    [TestCase("InvalidValue")]
    public void GetFileStorageType_When_InvalidValue_ShouldReturnLocal(string? fileStorage)
    {
        // Arrange
        var settings = new FeaturesSettings { FileStorage = fileStorage };
        _optionsMock.Setup(x => x.Value).Returns(settings);
        _service = new FeaturesSettingsService(_optionsMock.Object);

        // Act
        var result = _service.GetFileStorageType();

        // Assert
        result.Should().Be(FileStorageTypes.Local);
    }

    [Test]
    [TestCase("AWS")]
    [TestCase("AmazonS3")]
    [TestCase("2")]
    public void GetFileStorageType_When_OtherSpellingOfAws_ShouldReturnLocal(string fileStorage)
    {
        // Arrange
        var settings = new FeaturesSettings { FileStorage = fileStorage };
        _optionsMock.Setup(x => x.Value).Returns(settings);
        _service = new FeaturesSettingsService(_optionsMock.Object);

        // Act
        var result = _service.GetFileStorageType();

        // Assert
        result.Should().Be(FileStorageTypes.Local);
    }
}
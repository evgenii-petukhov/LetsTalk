using FluentAssertions;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Core.Features.Profile.Queries.GetProfile;
using LetsTalk.Server.API.Models.Profile;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.Operations.Tests;

[TestFixture]
public class ProfileOperationsTests
{
    private const string FirstName = "Ann";
    private const string LastName = "Lee";

    private OperationsFixture _fixture = null!;
    private ProfileOperations _operations = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new OperationsFixture();
        _operations = new ProfileOperations(_fixture.Mediator.Object, _fixture.Mapper, _fixture.SignPackageService);
    }

    [Test]
    public async Task GetProfileAsync_WhenCalled_ShouldSendGetProfileQueryOfTheAccount()
    {
        // Arrange
        var profile = new ProfileDto { Id = OperationsFixture.AccountId };
        _fixture.Returns(profile);

        // Act
        var result = await _operations.GetProfileAsync(OperationsFixture.AccountId, CancellationToken.None);

        // Assert
        result.Should().BeSameAs(profile);
        _fixture.ShouldHaveSent(new GetProfileQuery(OperationsFixture.AccountId));
    }

    [Test]
    public async Task UpdateProfileAsync_WhenValid_ShouldSendTheCommandForTheAccount()
    {
        // Arrange
        var profile = new ProfileDto { FirstName = FirstName };
        _fixture.Returns(profile);

        // Act
        var result = await _operations.UpdateProfileAsync(
            OperationsFixture.AccountId,
            new UpdateProfileRequest
            {
                FirstName = FirstName,
                LastName = LastName,
                Image = OperationsFixture.Image(OperationsFixture.ValidSignature)
            },
            CancellationToken.None);

        // Assert
        result.Should().BeSameAs(profile);
        _fixture.ShouldHaveSent(new UpdateProfileCommand
        {
            AccountId = OperationsFixture.AccountId,
            FirstName = FirstName,
            LastName = LastName,
            Image = OperationsFixture.Image(OperationsFixture.ValidSignature)
        });
    }

    [TestCase(null, LastName, null, "FirstName")]
    [TestCase(FirstName, "", null, "LastName")]
    [TestCase(FirstName, LastName, "forged", "Image")]
    public Task UpdateProfileAsync_WhenTheRequestIsInvalid_ShouldThrowBadRequestAndSendNothing(
        string? firstName, string? lastName, string? signature, string field) =>
        _fixture.ShouldRejectAsync(
            () => _operations.UpdateProfileAsync(
                OperationsFixture.AccountId,
                new UpdateProfileRequest
                {
                    FirstName = firstName,
                    LastName = lastName,
                    Image = signature == null ? null : OperationsFixture.Image(signature)
                },
                CancellationToken.None),
            field);
}

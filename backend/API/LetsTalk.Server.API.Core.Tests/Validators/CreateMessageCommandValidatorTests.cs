using FluentAssertions;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Core.Features.Message.Commands.CreateMessage;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using Moq;

namespace LetsTalk.Server.API.Core.Tests.Validators;

[TestFixture]
public class CreateMessageCommandValidatorTests
{
    private const string SampleChatId = "1";
    private const string SampleSenderId = "2";
    private const string ChatErrorMessage = "Chat must exist";

    private CreateMessageCommandValidator _validator;
    private Mock<IChatAgnosticService> _mockChatAgnosticService;

    [SetUp]
    public void SetUp()
    {
        _mockChatAgnosticService = new Mock<IChatAgnosticService>();
        _validator = new(_mockChatAgnosticService.Object);
    }

    [Test]
    public async Task ValidateAsync_WhenSenderIsNotChatMember_ShouldContainChatError()
    {
        // Arrange
        var request = new CreateMessageCommand
        {
            ChatId = SampleChatId,
            SenderId = SampleSenderId
        };

        // Act
        var validationResult = await _validator.ValidateAsync(request);

        // Assert
        validationResult.Errors.Select(error => error.ErrorMessage).Should().BeEquivalentTo([ChatErrorMessage]);
        _mockChatAgnosticService.Verify(
            x => x.IsAccountChatMemberAsync(SampleChatId, SampleSenderId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task ValidateAsync_WhenSenderIsChatMember_ShouldBeValid()
    {
        // Arrange
        var request = new CreateMessageCommand
        {
            ChatId = SampleChatId,
            SenderId = SampleSenderId
        };

        _mockChatAgnosticService
            .Setup(x => x.IsAccountChatMemberAsync(SampleChatId, SampleSenderId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var validationResult = await _validator.ValidateAsync(request);

        // Assert
        validationResult.IsValid.Should().BeTrue();
    }

    [TestCase(null)]
    [TestCase(" ")]
    public async Task ValidateAsync_WhenChatIdIsBlank_ShouldContainChatErrorWithoutQuery(string? chatId)
    {
        // Arrange
        var request = new CreateMessageCommand
        {
            ChatId = chatId,
            SenderId = SampleSenderId
        };

        // Act
        var validationResult = await _validator.ValidateAsync(request);

        // Assert
        validationResult.Errors.Select(error => error.ErrorMessage).Should().BeEquivalentTo([ChatErrorMessage]);
        _mockChatAgnosticService.VerifyNoOtherCalls();
    }
}

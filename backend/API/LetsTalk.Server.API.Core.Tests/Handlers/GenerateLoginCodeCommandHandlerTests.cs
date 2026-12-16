using FluentAssertions;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Core.Features.Authentication.Commands.GenerateLoginCode;
using LetsTalk.Server.Authentication.Client.Abstractions;
using LetsTalk.Server.API.Middleware.Exceptions;
using LetsTalk.Server.Email;
using Moq;

namespace LetsTalk.Server.API.Core.Tests.Handlers;

[TestFixture]
public class GenerateLoginCodeCommandHandlerTests
{
    private Mock<IAuthenticationClient> _authenticationClientMock;
    private Mock<IEmailQueue> _queueMock;
    private GenerateLoginCodeCommandHandler _handler;

    [SetUp]
    public void SetUp()
    {
        _authenticationClientMock = new Mock<IAuthenticationClient>();
        _queueMock = new Mock<IEmailQueue>();
        _handler = new GenerateLoginCodeCommandHandler(_authenticationClientMock.Object, _queueMock.Object);
    }

    [Test]
    public async Task Handle_WhenCodeIsCreated_ShouldReturnResponseAndQueueTheEmail()
    {
        // Arrange
        var email = "test@example.com";
        var code = 123456;
        var ttl = 300;
        var command = new GenerateLoginCodeCommand(email);
        var cancellationToken = CancellationToken.None;

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(email.ToLowerInvariant()))
            .ReturnsAsync((code, true, ttl));

        // Act
        var result = await _handler.Handle(command, cancellationToken);

        // Assert
        result.Should().NotBeNull();
        result.CodeValidInSeconds.Should().Be(ttl);

        // Verify email was sent
        _queueMock.Verify(
            x => x.EnqueueAsync(
                It.Is<EmailMessage>(req => 
                    req.Address == email.ToLowerInvariant() &&
                    req.Subject == "Your LetsTalk verification code" &&
                    req.PlainText!.Contains(code.ToString())),
                cancellationToken),
            Times.Once);
    }

    [Test]
    public async Task Handle_WhenCodeIsNotCreated_ShouldReturnResponseWithoutSendingEmail()
    {
        // Arrange
        var email = "test@example.com";
        var code = 123456;
        var ttl = 300;
        var command = new GenerateLoginCodeCommand(email);
        var cancellationToken = CancellationToken.None;

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(email.ToLowerInvariant()))
            .ReturnsAsync((code, false, ttl));

        // Act
        var result = await _handler.Handle(command, cancellationToken);

        // Assert
        result.Should().NotBeNull();
        result.CodeValidInSeconds.Should().Be(ttl);

        // Verify no email was sent
        _queueMock.Verify(
            x => x.EnqueueAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task Handle_WhenEmailHasWhitespace_ShouldTrimAndNormalizeEmail()
    {
        // Arrange
        var email = "  TEST@EXAMPLE.COM  ";
        var normalizedEmail = "test@example.com";
        var code = 123456;
        var ttl = 300;
        var command = new GenerateLoginCodeCommand(email);
        var cancellationToken = CancellationToken.None;

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(normalizedEmail))
            .ReturnsAsync((code, true, ttl));

        // Act
        var result = await _handler.Handle(command, cancellationToken);

        // Assert
        result.Should().NotBeNull();
        result.CodeValidInSeconds.Should().Be(ttl);

        // Verify that the email was normalized
        _authenticationClientMock.Verify(
            x => x.GenerateLoginCodeAsync(normalizedEmail),
            Times.Once);

        _queueMock.Verify(
            x => x.EnqueueAsync(
                It.Is<EmailMessage>(req => req.Address == normalizedEmail),
                cancellationToken),
            Times.Once);
    }

    [Test]
    public async Task Handle_WhenCodeIsCreated_ShouldSendEmailWithCorrectContent()
    {
        // Arrange
        var email = "test@example.com";
        var code = 987654;
        var ttl = 600;
        var command = new GenerateLoginCodeCommand(email);
        var cancellationToken = CancellationToken.None;

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(email.ToLowerInvariant()))
            .ReturnsAsync((code, true, ttl));

        // Act
        await _handler.Handle(command, cancellationToken);

        // Assert
        _queueMock.Verify(
            x => x.EnqueueAsync(
                It.Is<EmailMessage>(req => 
                    req.Address == email.ToLowerInvariant() &&
                    req.Subject == "Your LetsTalk verification code" &&
                    req.PlainText == $"Your LetsTalk verification code is:\r\n\r\n{code}\r\n\r\nUse this code to sign in to LetsTalk.\r\n\r\nIf you did not request this code, you can ignore this email.\r\n\r\nAll the best,\r\nLetsTalk team."),
                cancellationToken),
            Times.Once);
    }

    [Test]
    public async Task Handle_WhenCancellationTokenProvided_ShouldPassItToTheQueue()
    {
        // Arrange
        var email = "test@example.com";
        var code = 123456;
        var ttl = 300;
        var command = new GenerateLoginCodeCommand(email);
        var cancellationToken = new CancellationToken(false);

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(email.ToLowerInvariant()))
            .ReturnsAsync((code, true, ttl));

        // Act
        await _handler.Handle(command, cancellationToken);

        // Assert
        _queueMock.Verify(
            x => x.EnqueueAsync(It.IsAny<EmailMessage>(), cancellationToken),
            Times.Once);
    }

    [Test]
    public async Task Handle_WhenTheQueueIsFull_ShouldThrowServiceUnavailableWithTheQueueExceptionInside()
    {
        // Arrange
        var email = "test@example.com";
        var command = new GenerateLoginCodeCommand(email);
        var queueFull = new EmailQueueFullException();

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(email))
            .ReturnsAsync((123456, true, 300));

        _queueMock
            .Setup(x => x.EnqueueAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(queueFull);

        // Act
        var act = () => _handler.Handle(command, CancellationToken.None);

        // Assert
        var exception = await act.Should().ThrowAsync<ServiceUnavailableException>();
        exception.Which.InnerException.Should().BeSameAs(queueFull);
    }

    [Test]
    public async Task Handle_WhenTheQueueIsFull_ShouldSayThatTheCodeStaysValidUntilItExpires()
    {
        // Arrange
        var email = "test@example.com";
        var command = new GenerateLoginCodeCommand(email);

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(email))
            .ReturnsAsync((123456, true, 300));

        _queueMock
            .Setup(x => x.EnqueueAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new EmailQueueFullException());

        // Act
        var act = () => _handler.Handle(command, CancellationToken.None);

        // Assert, the code is stored already, so asking again sends no email until it expires
        var exception = await act.Should().ThrowAsync<ServiceUnavailableException>();
        exception.Which.Message.Should().Contain("stays valid").And.Contain("expires").And.NotContain("try again later");
    }

    [Test]
    public void Handle_WhenAuthenticationClientThrowsException_ShouldPropagateException()
    {
        // Arrange
        var email = "test@example.com";
        var command = new GenerateLoginCodeCommand(email);
        var cancellationToken = CancellationToken.None;

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(email.ToLowerInvariant()))
            .ThrowsAsync(new InvalidOperationException("Authentication service error"));

        // Act & Assert
        Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.Handle(command, cancellationToken));
    }

    [Test]
    public void Handle_WhenQueueThrowsException_ShouldPropagateException()
    {
        // Arrange
        var email = "test@example.com";
        var code = 123456;
        var ttl = 300;
        var command = new GenerateLoginCodeCommand(email);
        var cancellationToken = CancellationToken.None;

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(email.ToLowerInvariant()))
            .ReturnsAsync((code, true, ttl));

        _queueMock
            .Setup(x => x.EnqueueAsync(It.IsAny<EmailMessage>(), cancellationToken))
            .ThrowsAsync(new InvalidOperationException("Queue error"));

        // Act & Assert
        Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.Handle(command, cancellationToken));
    }

    [Test]
    public async Task Handle_WhenTtlIsZero_ShouldReturnZeroTtl()
    {
        // Arrange
        var email = "test@example.com";
        var code = 123456;
        var ttl = 0;
        var command = new GenerateLoginCodeCommand(email);
        var cancellationToken = CancellationToken.None;

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(email.ToLowerInvariant()))
            .ReturnsAsync((code, true, ttl));

        // Act
        var result = await _handler.Handle(command, cancellationToken);

        // Assert
        result.Should().NotBeNull();
        result.CodeValidInSeconds.Should().Be(0);

        // Email should still be sent if code was created
        _queueMock.Verify(
            x => x.EnqueueAsync(It.IsAny<EmailMessage>(), cancellationToken),
            Times.Once);
    }

    [Test]
    public async Task Handle_WhenCodeIsZero_ShouldStillSendEmailWithZeroCode()
    {
        // Arrange
        var email = "test@example.com";
        var code = 0;
        var ttl = 300;
        var command = new GenerateLoginCodeCommand(email);
        var cancellationToken = CancellationToken.None;

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(email.ToLowerInvariant()))
            .ReturnsAsync((code, true, ttl));

        // Act
        var result = await _handler.Handle(command, cancellationToken);

        // Assert
        result.Should().NotBeNull();
        result.CodeValidInSeconds.Should().Be(ttl);

        _queueMock.Verify(
            x => x.EnqueueAsync(
                It.Is<EmailMessage>(req => req.PlainText!.Contains("0")),
                cancellationToken),
            Times.Once);
    }

    [Test]
    public async Task Handle_WhenEmailIsAlreadyLowercase_ShouldNotChangeEmail()
    {
        // Arrange
        var email = "test@example.com";
        var code = 123456;
        var ttl = 300;
        var command = new GenerateLoginCodeCommand(email);
        var cancellationToken = CancellationToken.None;

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(email))
            .ReturnsAsync((code, true, ttl));

        // Act
        await _handler.Handle(command, cancellationToken);

        // Assert
        _authenticationClientMock.Verify(
            x => x.GenerateLoginCodeAsync(email),
            Times.Once);

        _queueMock.Verify(
            x => x.EnqueueAsync(
                It.Is<EmailMessage>(req => req.Address == email),
                cancellationToken),
            Times.Once);
    }

    [Test]
    public async Task Handle_WhenMultipleCallsWithSameEmail_ShouldNormalizeConsistently()
    {
        // Arrange
        var email1 = "TEST@EXAMPLE.COM";
        var email2 = "test@example.com";
        var email3 = "  Test@Example.Com  ";
        var normalizedEmail = "test@example.com";
        var code = 123456;
        var ttl = 300;

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(normalizedEmail))
            .ReturnsAsync((code, true, ttl));

        // Act
        await _handler.Handle(new GenerateLoginCodeCommand(email1), CancellationToken.None);
        await _handler.Handle(new GenerateLoginCodeCommand(email2), CancellationToken.None);
        await _handler.Handle(new GenerateLoginCodeCommand(email3), CancellationToken.None);

        // Assert
        _authenticationClientMock.Verify(
            x => x.GenerateLoginCodeAsync(normalizedEmail),
            Times.Exactly(3));

        _queueMock.Verify(
            x => x.EnqueueAsync(
                It.Is<EmailMessage>(req => req.Address == normalizedEmail),
                It.IsAny<CancellationToken>()),
            Times.Exactly(3));
    }

    [Test]
    public async Task Handle_WhenEmailTemplateContainsCode_ShouldFormatCorrectly()
    {
        // Arrange
        var email = "test@example.com";
        var code = 555777;
        var ttl = 300;
        var command = new GenerateLoginCodeCommand(email);
        var cancellationToken = CancellationToken.None;

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(email.ToLowerInvariant()))
            .ReturnsAsync((code, true, ttl));

        // Act
        await _handler.Handle(command, cancellationToken);

        // Assert
        _queueMock.Verify(
            x => x.EnqueueAsync(
                It.Is<EmailMessage>(req => 
                    req.PlainText!.StartsWith("Your LetsTalk verification code is:") &&
                    req.PlainText.Contains("555777") &&
                    req.PlainText.Contains("All the best,") &&
                    req.PlainText.Contains("LetsTalk team.")),
                cancellationToken),
            Times.Once);
    }

    [Test]
    public async Task Handle_WhenValidRequest_ShouldFollowCompleteWorkflow()
    {
        // Arrange
        var email = "  User@Domain.COM  ";
        var normalizedEmail = "user@domain.com";
        var code = 999888;
        var ttl = 450;
        var command = new GenerateLoginCodeCommand(email);
        var cancellationToken = CancellationToken.None;

        _authenticationClientMock
            .Setup(x => x.GenerateLoginCodeAsync(normalizedEmail))
            .ReturnsAsync((code, true, ttl));

        // Act
        var result = await _handler.Handle(command, cancellationToken);

        // Assert
        result.Should().NotBeNull();
        result.CodeValidInSeconds.Should().Be(ttl);

        // Verify the complete workflow
        _authenticationClientMock.Verify(
            x => x.GenerateLoginCodeAsync(normalizedEmail),
            Times.Once);

        _queueMock.Verify(
            x => x.EnqueueAsync(
                It.Is<EmailMessage>(req => 
                    req.Address == normalizedEmail &&
                    req.Subject == "Your LetsTalk verification code" &&
                    req.PlainText!.Contains(code.ToString()) &&
                    req.Html!.Contains(code.ToString())),
                cancellationToken),
            Times.Once);
    }
}
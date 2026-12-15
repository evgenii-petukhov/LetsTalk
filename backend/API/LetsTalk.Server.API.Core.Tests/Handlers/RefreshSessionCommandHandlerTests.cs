using LetsTalk.Server.Models.Dtos;
using AutoMapper;
using FluentAssertions;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Core.Features.Authentication.Commands.RefreshSession;
using LetsTalk.Server.Authentication.Client.Abstractions;
using Moq;

namespace LetsTalk.Server.API.Core.Tests.Handlers;

[TestFixture]
public class RefreshSessionCommandHandlerTests
{
    private const string RefreshToken = "refresh-token";
    private const string NewRefreshToken = "new-refresh-token";
    private const string AccessToken = "access-token";

    private static readonly DateTime AccessExpiresAt = new(2030, 1, 1, 0, 15, 0, DateTimeKind.Utc);
    private static readonly DateTime RefreshExpiresAt = new(2030, 1, 31, 0, 0, 0, DateTimeKind.Utc);

    private Mock<IAuthenticationClient> _authenticationClientMock;
    private Mock<IMapper> _mapperMock;
    private RefreshSessionCommandHandler _handler;

    [SetUp]
    public void SetUp()
    {
        _authenticationClientMock = new Mock<IAuthenticationClient>();
        _mapperMock = new Mock<IMapper>();
        _handler = new RefreshSessionCommandHandler(_authenticationClientMock.Object, _mapperMock.Object);
    }

    [Test]
    public async Task Handle_WhenRefreshTokenAccepted_ShouldReturnBothTokensAndTheirExpiry()
    {
        // Arrange
        _authenticationClientMock
            .Setup(x => x.RefreshSessionAsync(RefreshToken))
            .ReturnsAsync(new AuthSession(AccessToken, AccessExpiresAt, NewRefreshToken, RefreshExpiresAt));
        _mapperMock
            .Setup(x => x.Map<SessionDto>(It.IsAny<AuthSession>()))
            .Returns(new SessionDto(AccessToken, AccessExpiresAt, NewRefreshToken, RefreshExpiresAt));

        // Act
        var result = await _handler.Handle(new RefreshSessionCommand(RefreshToken), CancellationToken.None);

        // Assert
        result.Should().Be(new SessionDto(AccessToken, AccessExpiresAt, NewRefreshToken, RefreshExpiresAt));
    }

    [Test]
    public async Task Handle_WhenRefreshTokenReusedWithinGrace_ShouldReturnTheAccessTokenOnly()
    {
        // Arrange
        _authenticationClientMock
            .Setup(x => x.RefreshSessionAsync(RefreshToken))
            .ReturnsAsync(new AuthSession(AccessToken, AccessExpiresAt, null, null));
        _mapperMock
            .Setup(x => x.Map<SessionDto>(It.IsAny<AuthSession>()))
            .Returns(new SessionDto(AccessToken, AccessExpiresAt, null, null));

        // Act
        var result = await _handler.Handle(new RefreshSessionCommand(RefreshToken), CancellationToken.None);

        // Assert
        result.Should().Be(new SessionDto(AccessToken, AccessExpiresAt, null, null));
    }

    [Test]
    public async Task Handle_WhenRefreshTokenRejected_ShouldReturnNull()
    {
        // Arrange
        _authenticationClientMock
            .Setup(x => x.RefreshSessionAsync(RefreshToken))
            .ReturnsAsync((AuthSession?)null);

        // Act
        var result = await _handler.Handle(new RefreshSessionCommand(RefreshToken), CancellationToken.None);

        // Assert
        result.Should().BeNull();
        _mapperMock.Verify(x => x.Map<SessionDto>(It.IsAny<AuthSession>()), Times.Never);
    }

    [Test]
    public async Task Handle_WhenAuthenticationServiceFails_ShouldPropagateTheException()
    {
        // Arrange: an outage must not look like a rejected token
        _authenticationClientMock
            .Setup(x => x.RefreshSessionAsync(RefreshToken))
            .ThrowsAsync(new InvalidOperationException("Authentication service error"));

        // Act
        var act = () => _handler.Handle(new RefreshSessionCommand(RefreshToken), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}

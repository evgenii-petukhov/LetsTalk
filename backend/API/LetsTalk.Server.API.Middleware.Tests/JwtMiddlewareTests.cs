using FluentAssertions;
using Grpc.Core;
using LetsTalk.Server.API.Middleware.Exceptions;
using LetsTalk.Server.Authentication.Client.Abstractions;
using LetsTalk.Server.Authentication.Contracts;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Moq;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace LetsTalk.Server.API.Middleware.Tests;

[TestFixture]
public class JwtMiddlewareTests
{
    private const string AuthorizationHeaderKey = "Authorization";
    private const string SampleToken = "token";
    private const string CookieToken = "cookie-token";
    private const string AuthorizationHeaderValue = $"Bearer {SampleToken}";
    private const string AccountIdKey = "AccountId";
    private const string TokenKey = "Token";
    private const string CredentialSourceKey = "CredentialSource";
    private const string CookieSource = "Cookie";
    private const string HeaderSource = "Header";
    private const string AccountIdValue = "1";
    private const string CookieAccountIdValue = "2";
    private const string CookieName = "auth-token";
    private const string CookieDomain = "example.com";
    private const string ExpiredCookieDate = "expires=Thu, 01 Jan 1970";

    private JwtMiddleware _jwtMiddleware;
    private Mock<RequestDelegate> _mockRequestDelegate;
    private Mock<IAuthenticationClient> _mockAuthenticationClient;
    private AuthCookieSettings _cookieSettings;
    private Mock<IAccountIdFormat> _mockAccountIdFormat;

    [SetUp]
    public void SetUp()
    {
        _mockRequestDelegate = new Mock<RequestDelegate>();
        _mockAuthenticationClient = new Mock<IAuthenticationClient>();
        _cookieSettings = new AuthCookieSettings();
        _mockAccountIdFormat = new Mock<IAccountIdFormat>();
        _mockAccountIdFormat.Setup(x => x.IsValid(It.IsAny<string>())).Returns(true);
        _jwtMiddleware = new JwtMiddleware(_mockRequestDelegate.Object);
    }

    [Test]
    public async Task InvokeAsync_WhenCookiePresent_ShouldSetAccountIdAndToken()
    {
        // Arrange
        var ctx = CreateContext(cookieToken: CookieToken);
        _mockAuthenticationClient
            .Setup(x => x.ValidateJwtTokenAsync(CookieToken))
            .ReturnsAsync(CookieAccountIdValue);

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            { AccountIdKey, CookieAccountIdValue },
            { TokenKey, CookieToken },
            { CredentialSourceKey, CookieSource }
        });
        _mockRequestDelegate.Verify(x => x.Invoke(ctx), Times.Once);
    }

    [Test]
    public async Task InvokeAsync_WhenOnlyAuthorizationHeader_ShouldSetAccountIdAndToken()
    {
        // Arrange
        var ctx = CreateContext(authorizationHeader: AuthorizationHeaderValue);
        _mockAuthenticationClient
            .Setup(x => x.ValidateJwtTokenAsync(SampleToken))
            .ReturnsAsync(AccountIdValue);

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            { AccountIdKey, AccountIdValue },
            { TokenKey, SampleToken },
            { CredentialSourceKey, HeaderSource }
        });
        _mockRequestDelegate.Verify(x => x.Invoke(ctx), Times.Once);
    }

    [Test]
    public async Task InvokeAsync_WhenBothPresentAndDifferent_ShouldUseCookie()
    {
        // Arrange
        var ctx = CreateContext(cookieToken: CookieToken, authorizationHeader: AuthorizationHeaderValue);
        _mockAuthenticationClient
            .Setup(x => x.ValidateJwtTokenAsync(CookieToken))
            .ReturnsAsync(CookieAccountIdValue);
        _mockAuthenticationClient
            .Setup(x => x.ValidateJwtTokenAsync(SampleToken))
            .ReturnsAsync(AccountIdValue);

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items[AccountIdKey].Should().Be(CookieAccountIdValue);
        ctx.Items[TokenKey].Should().Be(CookieToken);
        ctx.Items[CredentialSourceKey].Should().Be(CookieSource);
        _mockAuthenticationClient.Verify(x => x.ValidateJwtTokenAsync(SampleToken), Times.Never);
    }

    [Test]
    public async Task InvokeAsync_WhenHeaderHasBearerPrefix_ShouldStoreBareToken()
    {
        // Arrange
        var ctx = CreateContext(authorizationHeader: AuthorizationHeaderValue);
        _mockAuthenticationClient
            .Setup(x => x.ValidateJwtTokenAsync(SampleToken))
            .ReturnsAsync(AccountIdValue);

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items[TokenKey].Should().Be(SampleToken);
    }

    [Test]
    public async Task InvokeAsync_WhenHeaderTokenInvalid_ShouldThrowUnauthorized()
    {
        // Arrange
        var ctx = CreateContext(authorizationHeader: AuthorizationHeaderValue);

        // Act
        Func<Task> f = async () => await Invoke(ctx);

        // Assert
        await f.Should().ThrowAsync<UnauthorizedAccessException>();
        _mockRequestDelegate.Verify(x => x.Invoke(ctx), Times.Never);
    }

    [Test]
    public async Task InvokeAsync_WhenHeaderTokenInvalid_ShouldNotSetCredentialSource()
    {
        // Arrange
        var ctx = CreateContext(authorizationHeader: AuthorizationHeaderValue);

        // Act
        Func<Task> f = async () => await Invoke(ctx);

        // Assert
        await f.Should().ThrowAsync<UnauthorizedAccessException>();
        ctx.Items.Should().NotContainKey(CredentialSourceKey);
    }

    [Test]
    public async Task InvokeAsync_WhenCookieInvalid_ShouldNotSetCredentialSource()
    {
        // Arrange
        var ctx = CreateContext(cookieToken: CookieToken);

        // Act
        await Invoke(ctx);

        // Assert: a rejected cookie is not a session, so the origin check has nothing to protect
        ctx.Items.Should().NotContainKey(CredentialSourceKey);
    }

    [Test]
    public async Task InvokeAsync_WhenNoCredential_ShouldContinueWithoutAccountId()
    {
        // Arrange
        var ctx = CreateContext();

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items.Should().BeEmpty();
        ctx.Response.Headers.SetCookie.Should().BeEmpty();
        _mockRequestDelegate.Verify(x => x.Invoke(ctx), Times.Once);
    }

    [Test]
    public async Task InvokeAsync_WhenCookieInvalid_ShouldContinueAnonymouslyAndDeleteCookie()
    {
        // Arrange
        var ctx = CreateContext(cookieToken: CookieToken);

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items.Should().BeEmpty();
        GetSetCookie(ctx).Should().Contain($"{CookieName}=;").And.Contain(ExpiredCookieDate);
        _mockRequestDelegate.Verify(x => x.Invoke(ctx), Times.Once);
    }

    [Test]
    public async Task InvokeAsync_WhenCookieRpcException_ShouldContinueAnonymouslyAndDeleteCookie()
    {
        // Arrange
        var ctx = CreateContext(cookieToken: CookieToken);
        _mockAuthenticationClient
            .Setup(x => x.ValidateJwtTokenAsync(CookieToken))
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unknown, "Invalid token")));

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items.Should().BeEmpty();
        GetSetCookie(ctx).Should().Contain($"{CookieName}=;").And.Contain(ExpiredCookieDate);
        _mockRequestDelegate.Verify(x => x.Invoke(ctx), Times.Once);
    }

    [TestCase(StatusCode.Unavailable)]
    [TestCase(StatusCode.DeadlineExceeded)]
    public async Task InvokeAsync_WhenCookieAndAuthServiceUnavailable_ShouldThrowServiceUnavailableAndKeepCookie(StatusCode statusCode)
    {
        // Arrange: the answer must not look like a sign-out (401); the cookie stays
        var ctx = CreateContext(cookieToken: CookieToken);
        _mockAuthenticationClient
            .Setup(x => x.ValidateJwtTokenAsync(CookieToken))
            .ThrowsAsync(new RpcException(new Status(statusCode, "Authentication service is not reachable")));

        // Act
        Func<Task> f = async () => await Invoke(ctx);

        // Assert
        await f.Should().ThrowAsync<ServiceUnavailableException>();
        ctx.Response.Headers.SetCookie.Should().BeEmpty();
        _mockRequestDelegate.Verify(x => x.Invoke(ctx), Times.Never);
    }

    [TestCase(StatusCode.Unavailable)]
    [TestCase(StatusCode.DeadlineExceeded)]
    public async Task InvokeAsync_WhenHeaderAndAuthServiceUnavailable_ShouldThrowServiceUnavailable(StatusCode statusCode)
    {
        // Arrange
        var ctx = CreateContext(authorizationHeader: AuthorizationHeaderValue);
        _mockAuthenticationClient
            .Setup(x => x.ValidateJwtTokenAsync(SampleToken))
            .ThrowsAsync(new RpcException(new Status(statusCode, "Authentication service is not reachable")));

        // Act
        Func<Task> f = async () => await Invoke(ctx);

        // Assert
        await f.Should().ThrowAsync<ServiceUnavailableException>();
        _mockRequestDelegate.Verify(x => x.Invoke(ctx), Times.Never);
    }

    [Test]
    public async Task InvokeAsync_WhenCookieInvalid_ShouldDeleteCookieWithConfiguredDomainAndPath()
    {
        // Arrange
        _cookieSettings.Domain = CookieDomain;
        var ctx = CreateContext(cookieToken: CookieToken);

        // Act
        await Invoke(ctx);

        // Assert
        GetSetCookie(ctx).ToLowerInvariant()
            .Should().Contain($"domain={CookieDomain}")
            .And.Contain("path=/")
            .And.Contain("httponly")
            .And.Contain("secure")
            .And.Contain("samesite=strict");
    }

    [Test]
    public async Task InvokeAsync_WhenValidCookieAndInvalidHeader_ShouldUseCookie()
    {
        // Arrange
        var ctx = CreateContext(cookieToken: CookieToken, authorizationHeader: AuthorizationHeaderValue);
        _mockAuthenticationClient
            .Setup(x => x.ValidateJwtTokenAsync(CookieToken))
            .ReturnsAsync(CookieAccountIdValue);

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items[AccountIdKey].Should().Be(CookieAccountIdValue);
        ctx.Items[TokenKey].Should().Be(CookieToken);
        _mockRequestDelegate.Verify(x => x.Invoke(ctx), Times.Once);
    }

    [Test]
    public async Task InvokeAsync_WhenCookieInvalidAndHeaderValid_ShouldUseHeaderAndDeleteCookie()
    {
        // Arrange
        var ctx = CreateContext(cookieToken: CookieToken, authorizationHeader: AuthorizationHeaderValue);
        _mockAuthenticationClient
            .Setup(x => x.ValidateJwtTokenAsync(SampleToken))
            .ReturnsAsync(AccountIdValue);

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items[AccountIdKey].Should().Be(AccountIdValue);
        ctx.Items[TokenKey].Should().Be(SampleToken);
        ctx.Items[CredentialSourceKey].Should().Be(HeaderSource);
        GetSetCookie(ctx).Should().Contain($"{CookieName}=;");
    }

    private static string GetSetCookie(HttpContext ctx) => ctx.Response.Headers.SetCookie.ToString();

    private HttpContext CreateContext(string? cookieToken = null, string? authorizationHeader = null)
    {
        HttpContext ctx = new DefaultHttpContext();

        if (cookieToken != null)
        {
            ctx.Request.Headers.Cookie = $"{CookieName}={cookieToken}";
        }

        if (authorizationHeader != null)
        {
            ctx.Request.Headers[AuthorizationHeaderKey] = authorizationHeader;
        }

        return ctx;
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task InvokeAsync_WhenValidatedTokenIsBackground_ShouldStoreThat(bool fromCookie)
    {
        // Arrange
        var token = CreateJwt(TokenUse.Background);
        var ctx = fromCookie
            ? CreateContext(cookieToken: token)
            : CreateContext(authorizationHeader: $"Bearer {token}");
        _mockAuthenticationClient.Setup(x => x.ValidateJwtTokenAsync(token)).ReturnsAsync(AccountIdValue);

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items.ContainsKey(BackgroundCredential.ItemKey).Should().BeTrue();
    }

    [TestCase(null)]
    [TestCase("other")]
    public async Task InvokeAsync_WhenValidatedTokenIsNotBackground_ShouldNotStoreTheFact(string? use)
    {
        // Arrange
        var token = CreateJwt(use);
        var ctx = CreateContext(authorizationHeader: $"Bearer {token}");
        _mockAuthenticationClient.Setup(x => x.ValidateJwtTokenAsync(token)).ReturnsAsync(AccountIdValue);

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items.ContainsKey(BackgroundCredential.ItemKey).Should().BeFalse();
    }

    [Test]
    public async Task InvokeAsync_WhenBackgroundTokenIsNotValid_ShouldNotStoreTheFact()
    {
        // Arrange: the claim counts only after the Authentication service has accepted the token
        var ctx = CreateContext(cookieToken: CreateJwt(TokenUse.Background));

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items.ContainsKey(BackgroundCredential.ItemKey).Should().BeFalse();
    }

    [TestCase("token")]
    [TestCase("not.a.jwt")]
    public async Task InvokeAsync_WhenValidatedTokenIsNotReadable_ShouldNotThrow(string token)
    {
        // Arrange
        var ctx = CreateContext(authorizationHeader: $"Bearer {token}");
        _mockAuthenticationClient.Setup(x => x.ValidateJwtTokenAsync(token)).ReturnsAsync(AccountIdValue);

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items.ContainsKey(BackgroundCredential.ItemKey).Should().BeFalse();
    }

    [Test]
    public async Task InvokeAsync_WhenCookieAccountIdHasTheOldForm_ShouldDeleteTheCookieAndNotSignIn()
    {
        // Arrange: a session from before the update (spec 008, FR-010)
        var ctx = CreateContext(cookieToken: CookieToken);
        _mockAuthenticationClient.Setup(x => x.ValidateJwtTokenAsync(CookieToken)).ReturnsAsync(CookieAccountIdValue);
        _mockAccountIdFormat.Setup(x => x.IsValid(CookieAccountIdValue)).Returns(false);

        // Act
        await Invoke(ctx);

        // Assert
        ctx.Items.Should().BeEmpty();
        ctx.Response.Headers.SetCookie.ToString().Should().Contain(CookieName).And.Contain(ExpiredCookieDate);
        _mockRequestDelegate.Verify(x => x.Invoke(ctx), Times.Once);
    }

    [Test]
    public async Task InvokeAsync_WhenHeaderAccountIdHasTheOldForm_ShouldThrowUnauthorized()
    {
        // Arrange
        var ctx = CreateContext(authorizationHeader: AuthorizationHeaderValue);
        _mockAuthenticationClient.Setup(x => x.ValidateJwtTokenAsync(SampleToken)).ReturnsAsync(AccountIdValue);
        _mockAccountIdFormat.Setup(x => x.IsValid(AccountIdValue)).Returns(false);

        // Act
        var act = () => Invoke(ctx);

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        ctx.Items.Should().NotContainKey(AccountIdKey);
        _mockRequestDelegate.Verify(x => x.Invoke(ctx), Times.Never);
    }

    private static string CreateJwt(string? use) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            claims: use is null ? [] : [new Claim(TokenUse.Claim, use)]));

    private Task Invoke(HttpContext ctx) => _jwtMiddleware.InvokeAsync(
        ctx,
        _mockAuthenticationClient.Object,
        _mockAccountIdFormat.Object,
        Options.Create(_cookieSettings));
}

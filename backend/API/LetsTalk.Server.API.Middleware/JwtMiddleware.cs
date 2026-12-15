using Grpc.Core;
using LetsTalk.Server.Authentication.Client.Abstractions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.API.Middleware;

public class JwtMiddleware(RequestDelegate next)
{
    private readonly RequestDelegate _next = next;

    public async Task InvokeAsync(
        HttpContext context,
        IAuthenticationClient authenticationClient,
        IAccountIdFormat accountIdFormat,
        IOptions<AuthCookieSettings> cookieSettingsOptions)
    {
        var cookieSettings = cookieSettingsOptions.Value;

        var cookieToken = context.Request.Cookies[cookieSettings.Name];
        if (!string.IsNullOrEmpty(cookieToken))
        {
            var accountId = await TryValidateCookieTokenAsync(context, authenticationClient, accountIdFormat, cookieSettings, cookieToken);
            if (accountId != null)
            {
                context.Items["AccountId"] = accountId;
                context.Items["Token"] = cookieToken;
                context.Items[CredentialSources.ItemKey] = CredentialSources.Cookie;
                BackgroundCredential.Remember(context, cookieToken);
                await _next(context);
                return;
            }
        }

        var headerToken = context.Request.Headers.Authorization.FirstOrDefault()?
            .Split(" ")
            .Last();

        if (!string.IsNullOrEmpty(headerToken))
        {
            try
            {
                var accountId = await authenticationClient.ValidateJwtTokenAsync(headerToken);
                if (accountId == null || !accountIdFormat.IsValid(accountId))
                {
                    throw new UnauthorizedAccessException("Invalid token");
                }

                context.Items["AccountId"] = accountId;
                context.Items["Token"] = headerToken;
                context.Items[CredentialSources.ItemKey] = CredentialSources.Header;
                BackgroundCredential.Remember(context, headerToken);
            }
            catch (RpcException ex) when (ex.IsUnavailable())
            {
                throw ex.ToServiceUnavailableException();
            }
            catch (RpcException)
            {
                throw new UnauthorizedAccessException("Invalid token");
            }
        }

        await _next(context);
    }

    // A session cookie that is no longer valid is treated as "not signed in" and removed from the browser,
    // because page scripts cannot remove an HttpOnly cookie. A temporarily unreachable Authentication
    // service must not look like a sign-out (the client drops its session on 401): the cookie is kept
    // and the request is answered with 503.
    private static async Task<string?> TryValidateCookieTokenAsync(
        HttpContext context,
        IAuthenticationClient authenticationClient,
        IAccountIdFormat accountIdFormat,
        AuthCookieSettings cookieSettings,
        string cookieToken)
    {
        try
        {
            var accountId = await authenticationClient.ValidateJwtTokenAsync(cookieToken);
            // An id in another form comes from a sign-in before the switch of spec 008 or under another secret (FR-010)
            if (accountId == null || !accountIdFormat.IsValid(accountId))
            {
                context.Response.DeleteAuthCookie(cookieSettings);
                return null;
            }

            return accountId;
        }
        catch (RpcException ex) when (ex.IsUnavailable())
        {
            throw ex.ToServiceUnavailableException();
        }
        catch (RpcException)
        {
            context.Response.DeleteAuthCookie(cookieSettings);
            return null;
        }
    }
}

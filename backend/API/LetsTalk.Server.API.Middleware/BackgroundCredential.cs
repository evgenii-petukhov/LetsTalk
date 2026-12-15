using System.IdentityModel.Tokens.Jwt;
using LetsTalk.Server.Authentication.Abstractions;
using Microsoft.AspNetCore.Http;

namespace LetsTalk.Server.API.Middleware;

/// <summary>Whether the current request was made with a background token (spec 008, FR-004).</summary>
public static class BackgroundCredential
{
    /// <summary>The key in <see cref="HttpContext.Items"/> that <see cref="JwtMiddleware"/> sets for such a request.</summary>
    public const string ItemKey = "BackgroundCredential";

    // Only for a token that the Authentication service has accepted: the claim is read without checking the signature
    internal static void Remember(HttpContext context, string validatedToken)
    {
        var handler = new JwtSecurityTokenHandler();
        if (!handler.CanReadToken(validatedToken))
        {
            return;
        }

        JwtSecurityToken token;
        try
        {
            token = handler.ReadJwtToken(validatedToken);
        }
        catch (ArgumentException)
        {
            return;
        }

        if (token.Claims.Any(claim => claim.Type == TokenUse.Claim && claim.Value == TokenUse.Background))
        {
            context.Items[ItemKey] = true;
        }
    }
}

using LetsTalk.Server.API.Middleware;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace LetsTalk.Server.API.Attributes;

/// <summary>
/// The action takes reports of the app's own background processes only: a signed-in user's credential gets 403
/// (spec 008, FR-004).
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class BackgroundCredentialOnlyAttribute : Attribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (!context.HttpContext.Items.ContainsKey(BackgroundCredential.ItemKey))
        {
            context.Result = new JsonResult(new { message = "Forbidden" }) { StatusCode = StatusCodes.Status403Forbidden };
        }
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PromptToInvoice.Application.Profiles;

namespace PromptToInvoice.Web.Infrastructure;

/// <summary>Marks a page that a logged-in user can open before the business profile is saved.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowWithoutProfileAttribute : Attribute;

/// <summary>PROF-06: a logged-in user without a business profile is sent to the profile form from every other page.</summary>
public sealed class RequireProfileFilter(IProfileService profiles) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        if (http.User.Identity?.IsAuthenticated == true
            && !context.ActionDescriptor.EndpointMetadata.OfType<AllowWithoutProfileAttribute>().Any()
            && !await profiles.ExistsAsync(http.RequestAborted))
        {
            context.Result = new RedirectToActionResult("Index", "Profile", null);
            return;
        }

        await next();
    }
}

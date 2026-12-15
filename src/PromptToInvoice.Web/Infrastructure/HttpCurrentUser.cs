using System.Security.Claims;
using PromptToInvoice.Application.Abstractions;

namespace PromptToInvoice.Web.Infrastructure;

/// <summary>Reads the signed-in user's id from the current HTTP request.</summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string? UserId
    {
        get
        {
            var user = accessor.HttpContext?.User;
            return user?.Identity?.IsAuthenticated == true
                ? user.FindFirstValue(ClaimTypes.NameIdentifier)
                : null;
        }
    }
}

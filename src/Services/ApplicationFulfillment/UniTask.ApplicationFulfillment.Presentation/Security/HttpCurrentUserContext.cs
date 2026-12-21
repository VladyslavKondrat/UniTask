using System.Security.Claims;
using UniTask.ApplicationFulfillment.Application.Ports;

namespace UniTask.ApplicationFulfillment.Presentation.Security;

internal sealed class HttpCurrentUserContext(IHttpContextAccessor httpContextAccessor) : ICurrentUserContext
{
    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public Guid? UserId
    {
        get
        {
            var rawSub = User?.FindFirstValue("sub");
            return Guid.TryParse(rawSub, out var parsedId) ? parsedId : null;
        }
    }

    public string? Email => User?.FindFirstValue("email");

    public Guid GetRequiredUserId()
    {
        return UserId ?? throw new UnauthorizedAccessException(
            "Authenticated user token does not contain a valid 'sub' GUID claim.");
    }

    public bool IsInRole(string role) => User?.IsInRole(role) == true;

    public bool HasScope(string scope)
    {
        if (User is null)
        {
            return false;
        }

        return User.FindAll("scope")
            .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Any(tokenScope => string.Equals(tokenScope, scope, StringComparison.Ordinal));
    }
}

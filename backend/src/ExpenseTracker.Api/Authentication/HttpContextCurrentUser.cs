using ExpenseTracker.Identity.Tokens;
using ExpenseTracker.SharedKernel.Security;

namespace ExpenseTracker.Api.Authentication;

/// <summary>Reads the caller from the validated token only (AUTH-FR-30). Never from a body, route or query.</summary>
public sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private System.Security.Claims.ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true && UserIdOrNull is not null;

    public Guid UserId => UserIdOrNull ?? throw new InvalidOperationException("No authenticated user.");
    public Guid SessionId => Guid.TryParse(Principal?.FindFirst(TokenService.SessionClaim)?.Value, out var id)
        ? id : throw new InvalidOperationException("No authenticated session.");

    private Guid? UserIdOrNull => Guid.TryParse(Principal?.FindFirst(TokenService.SubjectClaim)?.Value, out var id) ? id : null;
}

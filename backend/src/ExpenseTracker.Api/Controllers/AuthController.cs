using ExpenseTracker.Api.Configuration;
using ExpenseTracker.Api.Contracts;
using ExpenseTracker.Api.Filters;
using ExpenseTracker.Api.Http;
using ExpenseTracker.Api.Validation;
using ExpenseTracker.Identity;
using ExpenseTracker.SharedKernel.Time;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Api.Controllers;

/// <summary>
/// Register, login, refresh, logout (authentication.md section 7). Only these four exist: there is deliberately no
/// profile edit, password change, reset or recovery route (AUTH-FR-32); unknown paths return 404/405.
/// Controllers hold no business rules: validate, call the service, map the result.
/// </summary>
[Route("api/auth")]
[AllowAnonymous]
public sealed class AuthController(
    AuthService auth,
    IValidator<RegisterRequest> registerValidator,
    IValidator<LoginRequest> loginValidator,
    IOptions<CookiesOptions> cookieOptions,
    IClock clock) : ApiControllerBase
{
    public const string AuthRateLimitPolicyRegister = "register";
    public const string AuthRateLimitPolicyRefresh = "refresh";

    [HttpPost("register")]
    [EnableRateLimiting(AuthRateLimitPolicyRegister)]
    public async Task<IActionResult> Register(
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] RegisterRequest? request,
        CancellationToken ct)
    {
        request ??= new RegisterRequest();
        var validation = await registerValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return Error(validation.ToAppError());

        var result = await auth.RegisterAsync(
            request.FullName!.Trim(), EmailNormalizer.Normalize(request.Email), request.Password!, ct);
        if (!result.IsSuccess) return Error(result.Error);

        SetRefreshCookie(result.Value);
        return StatusCode(StatusCodes.Status201Created, ToResponse(result.Value));
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] LoginRequest? request,
        CancellationToken ct)
    {
        request ??= new LoginRequest();
        var validation = await loginValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return Error(validation.ToAppError());

        var result = await auth.LoginAsync(EmailNormalizer.Normalize(request.Email), request.Password!, ClientIp.Of(HttpContext), ct);
        if (!result.IsSuccess) return Error(result.Error);

        SetRefreshCookie(result.Value);
        return Ok(ToResponse(result.Value));
    }

    [HttpPost("refresh")]
    [EnableRateLimiting(AuthRateLimitPolicyRefresh)]
    [RequireSameOrigin]
    public async Task<IActionResult> Refresh(CancellationToken ct)
    {
        var result = await auth.RefreshAsync(Request.Cookies[CookiesOptions.RefreshCookieName], ct);
        if (!result.IsSuccess)
        {
            // A 409 (benign race) keeps the cookie: the winning response has already set the new one.
            if (result.Error.Status == StatusCodes.Status401Unauthorized) ClearRefreshCookie();
            return Error(result.Error);
        }

        SetRefreshCookie(result.Value);
        return Ok(ToResponse(result.Value));
    }

    [HttpPost("logout")]
    [RequireSameOrigin]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        string? bearer = null;
        var header = Request.Headers.Authorization.FirstOrDefault();
        if (header is not null && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            bearer = header["Bearer ".Length..].Trim();

        await auth.LogoutAsync(Request.Cookies[CookiesOptions.RefreshCookieName], bearer, ct);
        ClearRefreshCookie();
        return NoContent(); // always 204: the caller's intent is already satisfied (AUTH-FR-28)
    }

    private static AuthResponse ToResponse(AuthTokens t) =>
        new(new UserResponse(t.User.Id, t.User.FullName, t.User.Email), t.AccessToken, "Bearer", t.ExpiresInSeconds);

    private CookieOptions BuildCookie() => new()
    {
        HttpOnly = true,                        // never readable by page scripts (AUTH-FR-19)
        Secure = cookieOptions.Value.Secure,
        SameSite = SameSiteMode.Strict,
        Path = CookiesOptions.RefreshCookiePath, // limited to the auth endpoints
        IsEssential = true,
    };

    private void SetRefreshCookie(AuthTokens tokens)
    {
        var options = BuildCookie();
        // Lives as long as the session can still be refreshed; never beyond the absolute limit.
        options.MaxAge = tokens.RefreshExpiresAt - clock.UtcNow;
        Response.Cookies.Append(CookiesOptions.RefreshCookieName, tokens.RefreshToken, options);
    }

    private void ClearRefreshCookie() => Response.Cookies.Delete(CookiesOptions.RefreshCookieName, BuildCookie());
}

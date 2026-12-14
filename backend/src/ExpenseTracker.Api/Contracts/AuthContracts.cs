namespace ExpenseTracker.Api.Contracts;

// Properties are nullable on purpose: a missing field must reach the validator (one 400 listing every
// failing field) instead of being rejected by model binding.
public sealed class RegisterRequest
{
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? ConfirmPassword { get; set; }
}

public sealed class LoginRequest
{
    public string? Email { get; set; }
    public string? Password { get; set; }
}

public sealed record UserResponse(Guid Id, string FullName, string Email);

/// <summary>Register, login and refresh share this shape. The refresh token is only in the cookie (AUTH-FR-19).</summary>
public sealed record AuthResponse(UserResponse User, string AccessToken, string TokenType, int ExpiresIn);

public sealed record ErrorBody(ErrorDetail Error);
public sealed record ErrorDetail(string Code, string Message, IReadOnlyList<FieldErrorDto>? Fields, string TraceId);
public sealed record FieldErrorDto(string Field, string Message);

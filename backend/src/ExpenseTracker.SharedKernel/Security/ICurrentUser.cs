namespace ExpenseTracker.SharedKernel.Security;

/// <summary>
/// Identity of the caller, taken only from the verified access token (AUTH-FR-30, AUTH-BR-11).
/// Modules must never read a user id from a request body or URL.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    Guid UserId { get; }
    Guid SessionId { get; }
}

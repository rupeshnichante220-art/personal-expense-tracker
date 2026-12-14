using ExpenseTracker.Api.Http;
using ExpenseTracker.SharedKernel.Errors;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>Turns an expected failure into the standard error body with its status and headers.</summary>
    protected IActionResult Error(AppError error)
    {
        ErrorWriter.ApplyHeaders(Response, error);
        return new ObjectResult(ErrorWriter.ToBody(error, HttpContext.TraceIdentifier)) { StatusCode = error.Status };
    }
}

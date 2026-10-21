using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace OnlineBanking.Api.Common;

/// <summary>
/// One place that turns exceptions into consistent JSON errors.
/// Business errors keep their message; anything unexpected becomes a generic 500 so we never leak
/// stack traces or SQL to the client (the details go to the server log instead).
/// </summary>
public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IProblemDetailsService problemDetails)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        ProblemDetails problem;
        if (exception is BankException bank)
        {
            problem = new ProblemDetails
            {
                Status = (int)bank.Status,
                Title = bank.Message,
                Extensions = { ["code"] = bank.Code },
            };
        }
        else
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", http.Request.Method, http.Request.Path);
            problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Something went wrong on our side. Please try again.",
                Extensions = { ["code"] = "internal_error" },
            };
        }

        http.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problem });
    }
}

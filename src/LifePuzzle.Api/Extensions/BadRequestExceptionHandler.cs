using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LifePuzzle.Api.Extensions;

/// <summary>
/// Turns a request ASP.NET Core can't bind (a missing or unparseable route/query parameter, an unreadable body)
/// into a Problem Details response with the exception's status code, usually 400. Without it, such requests
/// reach the default exception handler as 500. Any other exception is left to that handler.
/// </summary>
public sealed class BadRequestExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException badRequest)
        {
            return false;
        }

        httpContext.Response.StatusCode = badRequest.StatusCode;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = badRequest.StatusCode,
                Title = "The request is invalid.",
                // Messages such as 'Failed to bind parameter "DateOnly from" from "x"' name the parameter and the
                // value the client itself sent, so they are safe to return.
                Detail = badRequest.Message,
            },
        });
    }
}

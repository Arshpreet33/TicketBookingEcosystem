using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace TheatreBeta.Api.Middleware;

internal sealed class BadHttpRequestExceptionHandler(
    ILogger<BadHttpRequestExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException badRequest)
            return false;

        logger.LogInformation(
            "Rejected malformed HTTP request with status {StatusCode}.",
            badRequest.StatusCode);

        httpContext.Response.StatusCode = badRequest.StatusCode;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = badRequest.StatusCode,
            Title = "Invalid request",
            Detail = "The request is missing or contains invalid values.",
            Instance = httpContext.Request.Path
        }, cancellationToken);

        return true;
    }
}

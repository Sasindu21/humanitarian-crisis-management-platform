using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianCrisis.Api.Middleware;

internal sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (httpContext.Response.HasStarted) return false;
        // The client disconnected (for example the browser left the page). SqlClient reports its own
        // cancellation as SqlException number 0 rather than OperationCanceledException, so check the
        // request state instead of the exception type. Nothing is returned to an absent client.
        if (httpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug("Request abandoned by the client. TraceId={TraceId} ExceptionType={ExceptionType}",
                httpContext.TraceIdentifier, exception.GetType().Name);
            return true;
        }

        // The route template and SQL error number identify the failing operation without logging
        // query values, request bodies or personal data. The endpoint is cleared before handlers
        // run, so it is read from the exception feature.
        var endpoint = httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint as RouteEndpoint;
        logger.LogError(
            "Unhandled request failure. TraceId={TraceId} ExceptionType={ExceptionType} InnerType={InnerType} SqlError={SqlError} Method={Method} Route={Route}",
            httpContext.TraceIdentifier,
            exception.GetType().Name,
            exception.InnerException?.GetType().Name,
            HumanitarianCrisis.Api.Data.SqlErrors.Number(exception),
            httpContext.Request.Method,
            endpoint?.RoutePattern.RawText ?? "unmatched");

        httpContext.Response.Clear();
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Detail = "The request could not be completed.",
            Instance = httpContext.Request.Path
        };
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;
        await httpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = problem
            });
        return true;
    }
}

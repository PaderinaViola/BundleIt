using System.Diagnostics;
using EShopService.Bundles.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace EShopService.Bundles.Presentation.Middleware;

internal sealed class BundlesExceptionHandler : IExceptionHandler
{
    private readonly ILogger<BundlesExceptionHandler> _logger;

    public BundlesExceptionHandler(ILogger<BundlesExceptionHandler> logger) => _logger = logger;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, errorCode, detail) = exception switch
        {
            DomainException domainException => (
                StatusCodes.Status422UnprocessableEntity,
                domainException.Code,
                domainException.Message),
            KeyNotFoundException notFoundException => (
                StatusCodes.Status404NotFound,
                "resource_not_found",
                notFoundException.Message),
            _ => (0, string.Empty, string.Empty)
        };

        if (statusCode == 0)
        {
            return false;
        }

        _logger.LogWarning(exception, "Bundle API request failed with {ErrorCode}.", errorCode);
        var traceId = Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;
        var problemDetails = new ProblemDetails
        {
            Type = $"https://bundleit.local/errors/{errorCode}",
            Title = statusCode == StatusCodes.Status404NotFound ? "Not Found" : "Unprocessable Entity",
            Status = statusCode,
            Detail = detail,
            Instance = httpContext.Request.Path,
            Extensions = new Dictionary<string, object?>
            {
                ["errorCode"] = errorCode,
                ["traceId"] = traceId
            }
        };

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            cancellationToken: cancellationToken);
        return true;
    }
}

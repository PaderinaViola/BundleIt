using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using EShopService.Billing.Domain.Exceptions;
using System.Text.Json;

namespace EShopService.Billing.Presentation.Middleware;

internal sealed class DomainExceptionHandler : IExceptionHandler
{
    private readonly ILogger<DomainExceptionHandler> _logger;

    public DomainExceptionHandler(ILogger<DomainExceptionHandler> logger) => _logger = logger;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DomainException domainException)
            return false;

        _logger.LogWarning(domainException, "Domain exception occurred: {Code}", domainException.Code);

        var statusCode = domainException switch
        {
            PaymentAmountMismatchException => StatusCodes.Status422UnprocessableEntity,
            PaymentDeadlineExceededException => StatusCodes.Status422UnprocessableEntity,
            PaymentDeclinedByProviderException => StatusCodes.Status422UnprocessableEntity,
            PaymentGatewayUnavailableException => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status422UnprocessableEntity
        };

        var traceId = httpContext.TraceIdentifier;
        var problemDetails = new ProblemDetails
        {
            Type = "https://billling-api.eshopservice.local/errors",
            Title = GetTitle(statusCode),
            Status = statusCode,
            Detail = domainException.Message,
            Instance = httpContext.Request.Path,
            Extensions = new Dictionary<string, object?>
            {
                { "errorCode", domainException.Code },
                { "traceId", traceId }
            }
        };

        if (statusCode == StatusCodes.Status503ServiceUnavailable)
        {
            httpContext.Response.Headers["Retry-After"] = "15";
        }

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }

    private static string GetTitle(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "Bad Request",
        StatusCodes.Status404NotFound => "Not Found",
        StatusCodes.Status409Conflict => "Conflict",
        StatusCodes.Status422UnprocessableEntity => "Unprocessable Entity",
        StatusCodes.Status503ServiceUnavailable => "Service Unavailable",
        _ => "An error occurred"
    };
}

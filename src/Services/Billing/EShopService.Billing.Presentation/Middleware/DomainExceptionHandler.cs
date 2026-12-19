using System.Diagnostics;
using EShopService.Billing.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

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
            MissingIdempotencyKeyException or InvalidIdempotencyKeyException => StatusCodes.Status400BadRequest,
            PaymentNotFoundException => StatusCodes.Status404NotFound,
            IdempotencyRequestInProgressException => StatusCodes.Status409Conflict,
            PaymentGatewayUnavailableException => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status422UnprocessableEntity
        };

        var traceId = Activity.Current?.TraceId.ToHexString() ?? ActivityTraceId.CreateRandom().ToHexString();
        var errorCode = domainException switch
        {
            PaymentAmountMismatchException => "billing.payment_amount_mismatch",
            PaymentGatewayUnavailableException => "billing.gateway_unavailable",
            _ => domainException.Code
        };
        var problemDetails = new ProblemDetails
        {
            Type = $"https://bundleit.local/errors/{errorCode}",
            Title = GetTitle(statusCode),
            Status = statusCode,
            Detail = domainException.Message,
            Instance = httpContext.Request.Path,
            Extensions = new Dictionary<string, object?>
            {
                ["errorCode"] = errorCode,
                ["traceId"] = traceId
            }
        };

        if (statusCode == StatusCodes.Status503ServiceUnavailable)
            httpContext.Response.Headers["Retry-After"] = "15";
        else if (statusCode == StatusCodes.Status409Conflict)
            httpContext.Response.Headers["Retry-After"] = "2";

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);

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

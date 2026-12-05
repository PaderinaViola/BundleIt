using System.Security.Cryptography;
using System.Text;
using EShopService.Billing.Application.Ports;
using EShopService.Billing.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace EShopService.Billing.Presentation.Middleware;

public sealed class IdempotencyMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<IdempotencyMiddleware> _logger;

    public IdempotencyMiddleware(RequestDelegate next, ILogger<IdempotencyMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IIdempotencyService idempotencyService)
    {
        // Only intercept POST requests (mutating operations)
        if (context.Request.Method != "POST")
        {
            await _next(context);
            return;
        }

        // Extract Idempotency-Key header
        if (!context.Request.Headers.TryGetValue("Idempotency-Key", out var idempotencyKeyHeader))
        {
            throw new MissingIdempotencyKeyException();
        }

        if (!Guid.TryParse(idempotencyKeyHeader.ToString(), out var idempotencyKey))
        {
            throw new InvalidIdempotencyKeyException();
        }

        // Read request body
        context.Request.EnableBuffering();
        var requestBody = await new StreamReader(context.Request.Body).ReadToEndAsync();
        context.Request.Body.Position = 0;

        // Calculate payload hash
        var payloadHash = CalculateSHA256(requestBody);
        var endpoint = context.Request.Path.Value ?? string.Empty;

        // Check for existing idempotent request
        var (exists, statusCode, responseBody) = await idempotencyService.CheckIdempotencyAsync(idempotencyKey, endpoint, payloadHash);

        if (exists)
        {
            // If we have a cached response with matching payload, return it
            if (statusCode.HasValue && responseBody != null)
            {
                context.Response.StatusCode = statusCode.Value;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(responseBody);
                return;
            }

            // If we have an idempotency key with different payload -> conflict
            throw new IdempotencyKeyConflictException(idempotencyKey);
        }

        // Capture original response body
        var originalBodyStream = context.Response.Body;
        using var responseBodyStream = new MemoryStream();
        context.Response.Body = responseBodyStream;

        try
        {
            await _next(context);

            // Store idempotent request
            var responseContent = Encoding.UTF8.GetString(responseBodyStream.ToArray());
            await idempotencyService.RecordIdempotentRequestAsync(
                idempotencyKey, endpoint, payloadHash, context.Response.StatusCode, responseContent);

            // Copy response back
            await responseBodyStream.CopyToAsync(originalBodyStream);
        }
        finally
        {
            context.Response.Body = originalBodyStream;
        }
    }

    private static string CalculateSHA256(string input)
    {
        using var sha256 = SHA256.Create();
        var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hashedBytes);
    }
}

using System.Net;
using Polly;
using Polly.CircuitBreaker;
using Polly.Bulkhead;
using Polly.Timeout;
using EShopService.Purchasing.Domain.Exceptions;

namespace EShopService.Purchasing.Infrastructure.Resilience;

internal static class BillingServiceResiliencePolicies
{
    /// <summary>
    /// Builds a Polly v8 resilience pipeline for the HTTP Billing Gateway adapter.
    /// Order (outer to inner):
    /// 1. Fallback / Exception Mapper
    /// 2. Total Request Timeout (7.5s)
    /// 3. Exponential Retry with Decorrelated Jitter (2 retries, 300ms base, retries 408/429/502/503/504 and timeouts)
    /// 4. Circuit Breaker (50% failure ratio, 30s sampling, min 10 requests, 15s break duration)
    /// 5. Bulkhead (20 concurrent calls)
    /// 6. Attempt Timeout (2.0s per attempt)
    /// </summary>
    public static ResiliencePipeline<HttpResponseMessage> BuildBillingServicePipeline()
    {
        var pipelineBuilder = new ResiliencePipelineBuilder<HttpResponseMessage>();

        // 1. Fallback / Exception Mapper: Convert infrastructure failures to domain exceptions
        pipelineBuilder.AddFallback(new FallbackStrategyOptions<HttpResponseMessage>
        {
            ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                .Handle<BrokenCircuitException>()
                .Handle<TimeoutRejectedException>()
                .Handle<OperationCanceledException>()
                .Build(),
            FallbackAction = static args =>
            {
                // Map infrastructure resilience failures to domain exception
                if (args.Outcome.Exception is BrokenCircuitException or TimeoutRejectedException)
                {
                    throw new PaymentGatewayUnavailableException(
                        "Payment service circuit breaker is open or request timed out");
                }

                throw args.Outcome.Exception ?? new PaymentGatewayUnavailableException("Payment service is unavailable");
            }
        });

        // 2. Total Request Timeout: 7.5s max for the entire operation
        pipelineBuilder.AddTimeout(new TimeoutStrategyOptions
        {
            Timeout = TimeSpan.FromMilliseconds(7500),
            TimeoutType = TimeoutType.Optimistic
        });

        // 3. Exponential Retry with Decorrelated Jitter
        pipelineBuilder.AddRetry(new RetryStrategyOptions<HttpResponseMessage>
        {
            ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                .Handle<HttpRequestException>()
                .Handle<OperationCanceledException>()
                .HandleResult(r => IsTransientFailure(r))
                .Build(),
            MaxRetryAttempts = 2,
            Delay = TimeSpan.FromMilliseconds(300),
            BackoffType = BackoffType.Exponential,
            UseJitter = true,
            DelayGenerator = GetDecorrelatedJitterDelay
        });

        // 4. Circuit Breaker: 50% failure ratio, 30s sampling, min 10 requests, 15s break duration
        pipelineBuilder.AddCircuitBreaker(new CircuitBreakerStrategyOptions<HttpResponseMessage>
        {
            FailureRatio = 0.5,
            SamplingDuration = TimeSpan.FromSeconds(30),
            MinimumThroughput = 10,
            BreakDuration = TimeSpan.FromSeconds(15),
            ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                .Handle<HttpRequestException>()
                .HandleResult(r => IsTransientFailure(r))
                .Build()
        });

        // 5. Bulkhead: Max 20 concurrent calls
        pipelineBuilder.AddBulkhead(new BulkheadStrategyOptions
        {
            MaxConcurrentOperations = 20,
            MaxQueueingActions = 10 // Additional queue capacity
        });

        // 6. Attempt Timeout: 2.0s per individual attempt
        pipelineBuilder.AddTimeout(new TimeoutStrategyOptions
        {
            Timeout = TimeSpan.FromMilliseconds(2000),
            TimeoutType = TimeoutType.Optimistic
        });

        return pipelineBuilder.Build();
    }

    private static bool IsTransientFailure(HttpResponseMessage response)
    {
        return response.StatusCode switch
        {
            HttpStatusCode.RequestTimeout => true,           // 408
            HttpStatusCode.TooManyRequests => true,          // 429
            HttpStatusCode.BadGateway => true,               // 502
            HttpStatusCode.ServiceUnavailable => true,       // 503
            HttpStatusCode.GatewayTimeout => true,           // 504
            _ => false
        };
    }

    private static ValueTask<TimeSpan> GetDecorrelatedJitterDelay(
        RetryDelayContext context)
    {
        // Decorrelated jitter formula: min(BaseDelay * (2 ^ retryCount), BaseDelay * Math.Exp(random))
        var baseDelayMs = 300;
        var exponentialDelayMs = baseDelayMs * Math.Pow(2, context.AttemptNumber - 1);
        var jitterDelayMs = baseDelayMs * Math.Exp(new Random().NextDouble() * Math.Log(Math.Min(exponentialDelayMs, 5000.0)) / 1000);

        return ValueTask.FromResult(TimeSpan.FromMilliseconds(Math.Min(jitterDelayMs, 5000)));
    }
}

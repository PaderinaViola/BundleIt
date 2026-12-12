## Chaos Simulator Calibration Report (AA Lab 6)

* **Team:** Viola Paderina
* **Generated at:** 05/12/2026, 22:05:05
* **Completed SRE Missions:** 3 / 3 (Mission 1: YES, Mission 2: YES, Mission 3: YES)

### Calibrated Pipeline Parameters (for `docs/architecture/resilience-policies.md`)

| Resilience Pipeline Parameter | `Invoicing -> Legacy ERP` (Mission 1) | `Ordering -> Payments.Api` (Missions 2 & 3) |
| :--- | :--- | :--- |
| **5-Layer Order** | `Fallback -> TotalTimeout -> Retry -> CB+Bulkhead -> AttemptTimeout` | `Fallback -> TotalTimeout -> Retry -> CB+Bulkhead -> AttemptTimeout` |
| **5. `AttemptTimeout`** | `1.5 s` | `3.0 s` |
| **4a. `Bulkhead` (`PermitLimit`)** | `15` slots | `50` slots |
| **4b. `Circuit Breaker`** | `FailureRatio: 50%`, `MinThroughput: 11`, `Break: 12.0 s` | `FailureRatio: 60%`, `MinThroughput: 10`, `Break: 12.0 s` |
| **3a. `Retry` (`MaxRetryAttempts`)** | `0` (exponential, `UseJitter = false`) | `3` (exponential, `BaseDelay = 1.0 s`, `UseJitter = true`) |
| **3b. `ShouldHandle`** | `502, 503, 504, 408, 429, Timeout` (FORBIDDEN: `400, 404, 422`) | `502, 503, 504, 408, 429, Timeout` (FORBIDDEN: `400, 404, 422`) |
| **3c. `Idempotency-Key`** | Passed from Command before `Retry` loop | Passed from Command before `Retry` loop (`0` double charges) |
| **2. `TotalRequestTimeout`** | `117.0 s` | `22.0 s` |
| **1. `Fallback` Strategy** | Store & Forward (`HTTP 202 PendingAccountingBooking`) | Controlled Fail Fast (`HTTP 503` + `Retry-After`) |

The `Invoicing -> Legacy ERP` column records a separate simulator mission, not a BundleIt pipeline. The BundleIt `Purchasing -> Billing` implementation MUST follow only the calibrated `Ordering -> Payments.Api` column and the normative BundleIt matrix below.

## BundleIt Resilience Specification (Lab 6)

**Scope:** The primary synchronous checkout call from `Purchasing` (Core) to `Billing / Payouts` (Generic), implemented by `EShopService.Purchasing.Application` calling its outbound `IPaymentGatewayPort`. The `HttpBillingGatewayAdapter` translates that port call into `POST /api/v1/payments/authorizations` on `EShopService.Billing`. The cross-context API is the Open Host Service / Published Language contract in `docs/contracts/openapi-billing.yaml`; Billing's external provider remains behind its own ACL.

### BundleIt Resilience Policy Matrix

| Policy | Calibrated behavior | BundleIt application |
|---|---|---|
| Caller and idempotency | `ConfirmPurchasePaymentCommandHandler` derives and persists a deterministic UUID `Idempotency-Key` (`K1`) **before** invoking `IPaymentGatewayPort`. | Forward the same key and identical request payload on every retry. Never create a key inside the retried HTTP operation. A new business attempt receives a new attempt number/key. |
| Outbound port and endpoint | `IPaymentGatewayPort` -> `HttpBillingGatewayAdapter` -> `POST /api/v1/payments/authorizations` | Send `Idempotency-Key: K1`; propagate the W3C `traceparent`. |
| 5-layer order | Outermost to innermost: `Fallback` -> `TotalRequestTimeout` -> `Retry` -> `Circuit Breaker + Bulkhead` -> `AttemptTimeout` | The innermost attempt timeout bounds each actual Billing HTTP attempt. |
| Attempt timeout | `3.0 s` per try | Cancels the attempt's `CancellationToken`; `TimeoutRejectedException` is transient. |
| Bulkhead | `PermitLimit = 50`; `QueueLimit = 25` | Limits concurrent outbound calls and queued work. |
| Circuit breaker | `FailureRatio = 60%` within `30 s`; `MinThroughput = 10`; `BreakDuration = 12.0 s` | Once the threshold is met, reject calls while open; permit one probe after the break duration. |
| Retry | `MaxRetryAttempts = 3`; exponential `BaseDelay = 1.0 s`; `UseJitter = true` | Up to four attempts total. Keep the same idempotency key and payload. For `409`, retry only `idempotency.request_in_progress` and wait for its response `Retry-After` (the Billing contract currently specifies 2 seconds). |
| Total request timeout | `22.0 s` | Encloses attempts and backoff delays; this is greater than the worst-case configured retry schedule. |
| Fallback | Controlled fail fast | Convert an open breaker or exhausted timeout to `PaymentGatewayUnavailableException`, then return RFC 9457 `503 Service Unavailable` with `Retry-After: 12`. Keep `errorCode: billing.gateway_unavailable`, `traceId`, and the documented problem response shape. |
| Retryable `ShouldHandle` | `502`, `503`, `504`, `408`, `429`, `TimeoutRejectedException`, and `HttpRequestException`; additionally `409` only when RFC 9457 `errorCode` is `idempotency.request_in_progress`, after honoring `Retry-After`. | Retry only these transient transport/service conditions. Do not retry other `409` conflicts. `BrokenCircuitException` is not retried. |
| Never retry: `400` | `validation.contract_violation`, `idempotency.key_required`, `idempotency.key_invalid` | Caller/request contract errors. |
| Never retry: `404` | `purchasing.purchase_not_found`, `billing.payment_not_found`, `bundles.bundle_not_found` | The target resource does not exist. |
| Never retry: `409` other than the allowed idempotency race | `purchasing.purchase_not_payable`, `purchasing.paid_purchase_cancellation`, `purchasing.refund_already_requested`, `purchasing.invalid_purchase_transition`, `purchasing.cart_already_checked_out` | Deterministic state conflicts; only `idempotency.request_in_progress` is retryable. |
| Never retry: `422` | `billing.payment_amount_mismatch`, `purchasing.payment_deadline_exceeded`, `purchasing.business_buyer_tax_id_required`, `purchasing.refund_window_closed`, `purchasing.refund_not_eligible`, `purchasing.refund_rejection_not_allowed`, `content.download_license_required`, `content.access_revocation_not_allowed`, `bundles.bundle_archived`, `bundles.empty_bundle`, `bundles.invalid_bundle_pricing`, `purchasing.cart_limit_exceeded`, `purchasing.invalid_quantity`, `purchasing.cart_currency_mismatch`, `purchasing.empty_cart`, `billing.insufficient_payout_balance`, `billing.gateway_declined`, `billing.gateway_response_invalid`, `idempotency.payload_mismatch` | Business invariants and payload/idempotency mismatches are terminal for this request. Preserve the downstream RFC 9457 status, `errorCode`, safe detail, and headers. |

The `400`, `404`, `409`, and `422` codes above follow `docs/architecture/rest-and-error-catalog.md`. Every error response remains `application/problem+json`; do not turn a known downstream problem into a success-shaped response. The configured 12-second fallback `Retry-After` is the Lab 6 calibrated Purchasing policy for this call; it is distinct from the Billing API's 2-second `Retry-After` on an in-progress idempotency claim.

**Timeout budget proof:**

$$\text{TotalRequestTimeout } (22.0\text{ s}) > (3 + 1) \times 3.0\text{ s} + (1.0\text{ s} + 2.0\text{ s} + 4.0\text{ s}) = 19.0\text{ s}$$

The three exponential delays are the maximum backoff schedule before jitter is applied; the 22-second outer timeout allows that retry schedule while still bounding total latency.

### Diagram 1 — Five-Layer Resilience Pipeline

```mermaid
flowchart LR
    Buyer[Buyer] --> Handler["ConfirmPurchasePaymentCommandHandler<br/>EShopService.Purchasing.Application"]
    Handler -->|"derive and persist deterministic Idempotency-Key = K1 first"| Port["IPaymentGatewayPort"]
    Port --> Fallback

    subgraph Pipeline["Resilience Pipeline: HttpBillingGatewayAdapter (IPaymentGatewayPort)"]
        direction LR
        Fallback["1. Fallback<br/>BrokenCircuitException / TimeoutRejectedException<br/>→ PaymentGatewayUnavailableException<br/>→ RFC 9457 HTTP 503 + Retry-After: 12"] --> TotalTimeout["2. TotalRequestTimeout<br/>22.0 s > 4 × 3.0 s + 7.0 s = 19.0 s"]
        TotalTimeout --> Retry["3. Retry (Backoff + Jitter)<br/>MaxRetryAttempts = 3; BaseDelay = 1.0 s<br/>UseJitter = true<br/>Transient only; never retry Lab 5 forbidden errorCodes"]
        Retry --> BreakerBulkhead["4. Circuit Breaker + Bulkhead<br/>CB: FailureRatio ≥ 60% in 30 s; MinThroughput = 10<br/>BreakDuration = 12.0 s<br/>Bulkhead: 50 parallel / 25 queued"]
        BreakerBulkhead --> AttemptTimeout["5. AttemptTimeout<br/>3.0 s per try; cancels CancellationToken"]
    end

    AttemptTimeout -->|"POST /api/v1/payments/authorizations<br/>Header: Idempotency-Key = K1"| Billing["EShopService.Billing"]

    classDef caller fill:#e8f1ff,stroke:#3769a5,color:#102a43,stroke-width:1.5px;
    classDef fallback fill:#fff0d9,stroke:#b36b00,color:#4a2b00,stroke-width:2px;
    classDef timeout fill:#f2eaff,stroke:#7040a0,color:#2e1748,stroke-width:1.5px;
    classDef retry fill:#e8f7e9,stroke:#318044,color:#173d20,stroke-width:1.5px;
    classDef protection fill:#fff6cc,stroke:#9b7a00,color:#403300,stroke-width:1.5px;
    classDef target fill:#e2f5f2,stroke:#22766a,color:#103b35,stroke-width:1.5px;
    class Handler,Port caller;
    class Fallback fallback;
    class TotalTimeout,AttemptTimeout timeout;
    class Retry retry;
    class BreakerBulkhead protection;
    class Billing target;
```

```mermaid
sequenceDiagram
    autonumber
    participant Buyer
    participant P as Purchasing Handler and Fallback
    participant R as Layer 3 Retry Max 3
    participant C as Layer 4 Circuit Breaker
    participant B as EShopService.Billing

    rect rgb(245, 248, 255)
        Note over Buyer,B: PHASE 1 - CLOSED
        Buyer->>P: Confirm payment with Idempotency-Key K1
        P->>R: Invoke IPaymentGatewayPort with K1
        R->>C: Attempt with K1
        C->>B: POST /api/v1/payments/authorizations (K1)
        alt Billing returns 503 or 3.0 s timeout
            B-->>C: 503 / timeout
            C-->>R: Transient failure recorded
            R->>C: Retry with same Idempotency-Key K1
            C->>B: Next POST with K1 and identical payload
            B-->>C: 503 / timeout
        end
        Note over C: In 30 s window: calls >= 10 and failures >= 60%<br/>State changes CLOSED to OPEN for 12.0 s
        R->>C: Next retry attempt
        C-->>R: BrokenCircuitException (0 ms)
        Note over R: BrokenCircuitException is not retryable<br/>Stop retry loop immediately
        R-->>P: BrokenCircuitException
        Note over P: FALLBACK - Controlled Fail Fast<br/>PaymentGatewayUnavailableException
        P-->>Buyer: RFC 9457 HTTP 503 + Retry-After 12
    end

    rect rgb(255, 247, 235)
        Note over Buyer,B: PHASE 2 - OPEN
        Buyer->>P: New buyer request with Idempotency-Key K2
        P->>R: Invoke port with K2
        R->>C: Call while breaker is open
        C-->>R: BrokenCircuitException (0 ms) - zero traffic to Billing
        R-->>P: BrokenCircuitException (not retried)
        P-->>Buyer: RFC 9457 HTTP 503 + Retry-After 12
    end

    rect rgb(239, 250, 241)
        Note over Buyer,B: PHASE 3 - After BreakDuration 12.0 s (HALF-OPEN)
        Buyer->>P: Probe request with Idempotency-Key K3
        P->>R: Invoke port with K3
        R->>C: One half-open probe allowed
        C->>B: POST /api/v1/payments/authorizations (K3)
        alt Billing is healthy again
            B-->>C: HTTP 200 OK
            C-->>R: Probe succeeded (HALF-OPEN to CLOSED)
            R-->>P: Payment authorization result
            P-->>Buyer: HTTP 200 OK
        else Billing still fails with 503 or Timeout
            B-->>C: HTTP 503 / timeout
            C-->>R: Probe failed (HALF-OPEN to OPEN, reset 12.0 s)
            R-->>P: BrokenCircuitException (triggers Fallback)
            P-->>Buyer: RFC 9457 HTTP 503 + Retry-After 12
        end
    end
```
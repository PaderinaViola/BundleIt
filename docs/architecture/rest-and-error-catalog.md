# REST Resource and Error Catalog (Stage 1)

This catalog defines a REST-first public API for the cooperating **Purchasing** and **Billing / Payouts** bounded contexts. Purchasing owns `Cart` and `Purchase` lifecycle decisions; Billing owns payment, refund-transfer, and payout records. Cross-context effects are coordinated through the versioned contracts and events described in the [context map](./context-map.md), not shared aggregate storage.

Mutating `POST` requests require a UUID `Idempotency-Key`; an identical retry replays the original result, while reusing the key with a different payload is rejected. Errors use the Billing contract's RFC 9457 `application/problem+json` shape, including `errorCode` and `traceId`. `GET` is safe and idempotent; `PUT` is idempotent by HTTP definition but not safe.

## REST resource and state machine catalog

| Microservice | HTTP method and URI path (/api/v1/...) | CQRS command / query | Required initial state -> target state of the aggregate | Success code (200/201/202/204) | Safe? | Idempotent (by definition / through Idempotency-Key)? |
|---|---|---|---|---|---|---|
| Purchasing | `POST /api/v1/purchases` | `StartPurchaseCommand` | `Purchase: (not created) -> Pending` (T1) | `201 Created` | No | Through `Idempotency-Key` |
| Purchasing | `GET /api/v1/purchases` | `GetBuyerPurchaseHistoryQuery` | `Purchase: any -> unchanged` (collection read) | `200 OK` | Yes | By definition |
| Purchasing | `GET /api/v1/purchases/{purchaseId}` | `GetPurchaseDetailsQuery` | `Purchase: any -> unchanged` (item read) | `200 OK` | Yes | By definition |
| Purchasing | `PUT /api/v1/purchases/{purchaseId}/billing-details` | `UpdatePurchaseBillingDetailsCommand` | `Purchase: Pending -> Pending` (replace the billing-details value object; no lifecycle transition) | `204 No Content` | No | By definition (`PUT` replaces this sub-resource) |
| Purchasing | `POST /api/v1/purchases/{purchaseId}/payments` | `AuthorizePurchasePaymentCommand` (orchestrates Billing authorization and confirms payment) | `Purchase: Pending -> Paid` (T3 on confirmed capture; then `Paid -> AccessGranted` via T5) | `200 OK` | No | Through `Idempotency-Key` |
| Purchasing | `POST /api/v1/purchases/{purchaseId}/cancellation` | `CancelUnpaidPurchaseCommand` | `Purchase: Pending -> Cancelled` (T4; expired or failed purchases may also be cancelled) | `204 No Content` | No | Through `Idempotency-Key` |
| Purchasing | `POST /api/v1/purchases/{purchaseId}/refund-requests` | `RequestRefundCommand` | `Purchase: AccessGranted -> RefundRequested` (T6; within 14 days, no open request) | `202 Accepted` | No | Through `Idempotency-Key` |
| Billing / Payouts | `POST /api/v1/payments/authorizations` | `AuthorizePayment` (`openapi-billing.yaml`) | `Payment: (not created) -> Captured` or `Declined`; on capture, Purchasing confirms `Purchase: Pending -> Paid` (T3) | `200 OK` | No | Through `Idempotency-Key` |
| Billing / Payouts | `GET /api/v1/payments/{paymentId}` | `GetPaymentById` (`openapi-billing.yaml`) | `Payment: any -> unchanged` (status read) | `200 OK` | Yes | By definition |
| Billing / Payouts | `POST /api/v1/payments/{paymentId}/refunds` | `IssuePaymentRefund` (`openapi-billing.yaml`) | `Payment: Captured -> Refunded`; after successful settlement, Purchasing completes `Purchase: RefundRequested -> Refunded` (T7) | `200 OK` | No | Through `Idempotency-Key` |
| Billing / Payouts | `POST /api/v1/payouts/disbursements` | `RequestArtistPayout` (`openapi-billing.yaml`) | `Payout: (not created) -> Processing` | `201 Created` | No | Through `Idempotency-Key` |

A successful `201 Created` response includes a `Location` header with the URI of the created resource: `/api/v1/purchases/{purchaseId}` for purchase creation and `/api/v1/payouts/{payoutId}` for payout creation. The Billing OpenAPI currently specifies `201` for payout creation; declare this `Location` header in that response when the contract is next synchronized with this catalog. A `204 No Content` response has no body. A refund request's `202 Accepted` means the request was accepted for eligibility/settlement processing, not that a refund has already been paid.

The Billing authorization route is the published Billing endpoint; the Purchasing payment route is an optional buyer-facing intent resource that delegates to it. Implementations should avoid exposing both as competing client entry points unless the orchestration boundary is explicit.

The billing-details `PUT` is scoped to the `billing-details` sub-resource, not a whole-aggregate overwrite. It is valid only while the purchase is `Pending`; commercial purchase validation still requires valid `BillingDetails` at purchase start/checkout, as specified by invariant #4.

## Error catalog

All error responses use RFC 9457 `application/problem+json`, with a stable `errorCode` and W3C `traceId`. The global exception handler maps domain and boundary failures; controllers do not construct ad-hoc error bodies.

| HTTP status | Typical condition | Example error codes / domain failures |
|---|---|---|
| `400 Bad Request` | Malformed request, invalid UUID, or failed request-shape validation | `bad_request` |
| `404 Not Found` | Referenced purchase or payment does not exist | `not_found` |
| `409 Conflict` | Aggregate transition conflict or an idempotency request is already in progress | `purchase_not_payable`, `idempotency.request_in_progress` |
| `422 Unprocessable Entity` | Request is valid in shape but violates a domain invariant, or its key is reused with a different payload | `payment_amount_mismatch`, `payment_deadline_exceeded`, `refund_window_closed`, `refund_not_eligible`, `insufficient_payout_balance`, `idempotency.payload_mismatch` |
| `503 Service Unavailable` | Payment or payout provider is unavailable after resilience retries | `billing.gateway_unavailable` |

Use the precise `errorCode` defined by the exception or published contract. Do not expose provider-specific gateway error strings outside Billing's ACL.

## RMM Level 3: state-dependent affordances

The API returns only actions legal in the current lifecycle state. The buyer-facing `Paid` label below is used only after T3 and T5 have completed; the underlying domain state is then `AccessGranted`, because the domain's brief `Paid` state is not yet refund-eligible.

`GET /api/v1/purchases/{purchaseId}` while pending:

```json
{
  "purchaseId": "a1b2c3d4-e5f6-4789-a012-3456789abcde",
  "status": "Pending",
  "_links": {
	"self": { "href": "/api/v1/purchases/a1b2c3d4-e5f6-4789-a012-3456789abcde" },
	"pay": {
	  "href": "/api/v1/purchases/a1b2c3d4-e5f6-4789-a012-3456789abcde/payments",
	  "method": "POST"
	},
	"cancel": {
	  "href": "/api/v1/purchases/a1b2c3d4-e5f6-4789-a012-3456789abcde/cancellation",
	  "method": "POST"
	}
  }
}
```

After payment is confirmed and access is granted, the response replaces `pay` and `cancel` with `request-refund`:

```json
{
  "purchaseId": "a1b2c3d4-e5f6-4789-a012-3456789abcde",
  "status": "Paid",
  "_links": {
	"self": { "href": "/api/v1/purchases/a1b2c3d4-e5f6-4789-a012-3456789abcde" },
	"request-refund": {
	  "href": "/api/v1/purchases/a1b2c3d4-e5f6-4789-a012-3456789abcde/refund-requests",
	  "method": "POST"
	}
  }
}
```

The refund affordance is omitted after the 14-day window closes and while a request is already open. The status/links are read-model output; aggregate guards remain authoritative if state changes between reading and following a link.

## Collection query, cursor pagination, and API style

`GET /api/v1/purchases` returns the buyer's purchase collection. It uses **keyset/cursor pagination**, not offset pagination: the opaque cursor resumes after the last stable sort-key tuple, so inserts or deletes before that point do not shift page boundaries and cause the offset drift/duplicates or omissions common under concurrent writes. Use `createdAtUtc` plus `purchaseId` as a deterministic cursor key for the default order; append `purchaseId` as a tie-breaker for every allowed sort.

- Allowed filters: `status`, `buyerId`, `createdFrom`, `createdTo` (UTC timestamps; an inclusive lower bound and exclusive upper bound).
- Allowed sort keys: `createdAtUtc:desc` (default), `totalAmount:asc`.
- `pageSize`: default `20`, maximum `100` (`maxPageSize = 100`).
- `cursor`: opaque continuation token from the previous response; omit it for the first page. Cursors are scoped to the filters and sort used to create them.

Example: `GET /api/v1/purchases?status=AccessGranted&buyerId=...&createdFrom=2026-01-01T00:00:00Z&sort=createdAtUtc:desc&pageSize=20`.

```json
{
  "items": [
	{
	  "purchaseId": "a1b2c3d4-e5f6-4789-a012-3456789abcde",
	  "status": "AccessGranted",
	  "createdAtUtc": "2026-11-27T14:30:00Z",
	  "totalAmount": { "amount": 25.00, "currency": "EUR" }
	}
  ],
  "pageSize": 20,
  "hasNextPage": true,
  "nextCursor": "eyJjcmVhdGVkQXRVdGMiOiIyMDI2LTExLTI3VDE0OjMwOjAwWiIsInB1cmNoYXNlSWQiOiJhMWIyYzNkNCJ9"
}
```

Treat `nextCursor` as opaque; clients must not construct or modify it. When there is no next page, return `hasNextPage: false` and `nextCursor: null`.

### Choosing REST, gRPC, or GraphQL

REST is the default for versioned, externally consumable resource and intention APIs: it is easy to inspect, cache for reads, and align with the Billing OpenAPI contract. Choose **gRPC** for high-throughput, low-latency internal calls with stable typed contracts—for example, between Content Library and Licensing watermarking/takedown workers—where binary transport and streaming are useful. Choose **GraphQL** for client-driven aggregation where a screen needs related data from several bounded contexts—for example, a creator/storefront dashboard querying Catalogue bundles, Purchasing ownership, and Billing payout balances in one UI request. GraphQL should remain a composition/read boundary and must not bypass service ownership or move cross-context business invariants out of their owning services.

## Task 1 — Stage 2: Server-side idempotency execution

The following flow applies to `POST /api/v1/payments/authorizations`. The request hash is SHA-256 over a canonical representation of the validated request body (stable property ordering and normalized JSON); serialize the digest as 64 lowercase hexadecimal characters. Scope key lookup to the normalized request path as well as the client-provided `Idempotency-Key`.

```mermaid
sequenceDiagram
    autonumber
    participant Client
    participant API as Billing API / Idempotency middleware
    participant DB as Billing SQL database (billing schema)
    participant Handler as AuthorizePaymentCommand handler
    participant Gateway as Payment Gateway ACL

    Client->>API: POST /api/v1/payments/authorizations<br/>Idempotency-Key: K + request body
    API->>API: Validate key; canonicalize body; compute SHA-256 RequestPayloadHash
    API->>DB: Look up (K, RequestPath)
    alt Path 1 — New key (no row)
        API->>DB: INSERT IdempotentRequest (InProgress)
        DB-->>API: Claim committed; unique composite PK owns this request
        API->>Handler: Execute AuthorizePaymentCommand
        Handler->>Gateway: Authorize/capture using the same stable idempotency key
        Gateway-->>Handler: Provider result
        Handler-->>API: Payment + response representation
        API->>DB: BEGIN SQL transaction
        API->>DB: INSERT Payment; UPDATE IdempotentRequest to Completed<br/>(save status code and exact ResponseBodyJson)
        API->>DB: COMMIT both writes atomically
        API-->>Client: Original ResponseStatusCode + ResponseBodyJson
    else Path 2 — Successful retry (Completed, matching hash)
        DB-->>API: Completed row + saved response
        API-->>Client: Saved status + body; Idempotent-Replayed: true<br/>(no command handler or gateway call)
    else Path 3 — Parallel race (InProgress)
        Note over API,DB: A competing insert losing the unique-key race is re-read here
        DB-->>API: InProgress row
        API-->>Client: 409 Conflict; Retry-After: 2<br/>errorCode: idempotency.request_in_progress
    else Path 4 — Parameter swap (hash mismatch)
        DB-->>API: Existing row has a different RequestPayloadHash
        API-->>Client: 422 Unprocessable Entity<br/>errorCode: idempotency.payload_mismatch
    end
```

The first insert claims the key using the composite primary key. If two requests both observe no row, only one insert can win; the losing request must re-read the row and follow the `InProgress` branch (or the mismatch branch if the payload differs). The winner commits the `Payment` and the completed response record together in one local SQL transaction, so neither can commit without the other. The external gateway is not part of this SQL transaction: the ACL must pass the same idempotency key to the provider, and reconciliation/outbox handling must cover a process failure after provider capture but before the local commit.

`billing.IdempotentRequests` schema:

| Column | SQL type | Constraints / meaning |
|---|---|---|
| `IdempotencyKey` | `uniqueidentifier` | First part of the composite primary key; client-generated stable UUID |
| `RequestPath` | `nvarchar(256)` | Second part of the composite primary key; normalized operation path |
| `RequestPayloadHash` | `char(64)` | Required lowercase hexadecimal SHA-256 digest |
| `Status` | `varchar(16)` | Required; `InProgress` or `Completed` |
| `ResponseStatusCode` | `smallint` | Nullable while in progress; required when completed |
| `ResponseBodyJson` | `nvarchar(max)` | Nullable while in progress; exact serialized response when completed |
| `CreatedAtUtc` | `datetimeoffset(7)` | Required UTC creation time |
| `ExpiresAtUtc` | `datetimeoffset(7)` | Required UTC expiry, 24 hours after creation; cleanup may remove expired rows |

**Primary key:** `(IdempotencyKey, RequestPath)`. Keep this table in the same Billing database and schema (`billing.*`) as `billing.Payments`: the idempotency claim, payment record, and completed response must participate in one local ACID transaction. A separate database/schema with an independent transaction would reintroduce the crash window that can double-charge or leave a payment without a replayable result. Expired `InProgress` claims also require operational recovery/reconciliation; expiry is retention, not proof that the provider did not process a charge.

**Client rule for `AGENTS.md`:** derive or obtain the key from the business intent (for example, `{purchaseId}:{attemptNumber}` encoded as a UUID, or passed as part of the command) and persist it before entering Polly's retry pipeline. Reuse that exact key and identical payload for every retry. Never call `Guid.NewGuid()` inside an HTTP method that Polly may execute more than once. A genuinely new payment attempt gets a new attempt number/key.

The OpenAPI contract defines the same idempotency outcomes: an in-flight request receives `409` with `idempotency.request_in_progress` and `Retry-After: 2`; a reused key with a different payload receives `422` with `idempotency.payload_mismatch`. RFC 9457 `type` values use the `https://bundleit.local/errors/{errorCode}` URI base, with Billing responses described in `docs/contracts/openapi-billing.yaml`.

## Task 2: RFC 9457 Problem Details error mapping matrix

All errors use `Content-Type: application/problem+json`. The standard envelope is:

```json
{
  "type": "https://bundleit.local/errors/{errorCode}",
  "title": "Short human-readable summary",
  "status": 422,
  "detail": "Specific explanation suitable for the caller",
  "instance": "/api/v1/resource",
  "errorCode": "domain.stable_code",
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736"
}
```

`errors` is additionally included as an array of field-level validation issues for `400` contract/schema errors. `traceId` is the W3C trace identifier associated with the incoming `traceparent` (32 lowercase hex characters); it is an extension member, as are `errorCode` and `errors`.

| HTTP status | Exception / condition and stable `errorCode` | Retriable? |
|---|---|---|
| `400 Bad Request` | Request/schema violations: `validation.contract_violation`; missing key: `idempotency.key_required`; malformed/non-UUID key: `idempotency.key_invalid` | No |
| `404 Not Found` | `purchasing.purchase_not_found`, `billing.payment_not_found`, `bundles.bundle_not_found` | No |
| `409 Conflict` | State conflicts: `purchasing.purchase_not_payable` (invariant #3 / T3), `purchasing.paid_purchase_cancellation` (#5 / T4), `purchasing.refund_already_requested` (#6 / T6), `purchasing.invalid_purchase_transition` (illegal transition), `purchasing.cart_already_checked_out` (#16); idempotency race: `idempotency.request_in_progress` (include `Retry-After: 2`) | Only `idempotency.request_in_progress`, after `Retry-After`; all other conflicts are not retriable |
| `422 Unprocessable Entity` | Domain invariants: **#1** `billing.payment_amount_mismatch`; **#2** `purchasing.payment_deadline_exceeded`; **#4** `purchasing.business_buyer_tax_id_required`; **#6** `purchasing.refund_window_closed`; **#7** `purchasing.refund_not_eligible` / `purchasing.refund_rejection_not_allowed`; **#8** `content.download_license_required`; **#9** `content.access_revocation_not_allowed`; **#10** `bundles.bundle_archived`; **#11** `bundles.empty_bundle`; **#12** `bundles.invalid_bundle_pricing`; **#13** `purchasing.cart_limit_exceeded`; **#14** `purchasing.invalid_quantity`; **#15** `purchasing.cart_currency_mismatch`; **#16** `purchasing.empty_cart`; **#17** `billing.insufficient_payout_balance`. Also ACL/domain-translated provider failures such as `billing.gateway_declined` and `billing.gateway_response_invalid`, and `idempotency.payload_mismatch`. | No |
| `503 Service Unavailable` | `billing.gateway_unavailable` (gateway outage or open circuit breaker); include `Retry-After` (15 seconds when the ADR circuit breaker is open) | Yes, with the identical `Idempotency-Key` and payload |

The matrix groups state-dependent failures separately from business-rule violations: invariant #3, #5, duplicate open request in #6, and the checked-out-cart branch in #16 are conflicts when the command is incompatible with the current aggregate state. The remaining domain conditions are non-retriable `422` responses. Provider transport outages are `503`, not ACL validation failures. Polly retries only transient failures; deterministic `400`, `404`, `409`, and `422` responses are not retried, except that a caller may retry an `InProgress` idempotency race after the indicated delay.

Example `422` response for invariant #1 (amount mismatch):

```http
HTTP/1.1 422 Unprocessable Content
Content-Type: application/problem+json
```

```json
{
  "type": "https://bundleit.local/errors/billing.payment_amount_mismatch",
  "title": "Domain rule violation",
  "status": 422,
  "detail": "Captured amount 20.00 EUR does not match Purchase PriceSnapshot 25.00 EUR.",
  "instance": "/api/v1/payments/authorizations",
  "errorCode": "billing.payment_amount_mismatch",
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736"
}
```

Example `400` OpenAPI schema validation response:

```http
HTTP/1.1 400 Bad Request
Content-Type: application/problem+json
```

```json
{
  "type": "https://bundleit.local/errors/validation.contract_violation",
  "title": "Request validation failed",
  "status": 400,
  "detail": "The request body does not conform to the AuthorizePaymentRequest schema.",
  "instance": "/api/v1/payments/authorizations",
  "errorCode": "validation.contract_violation",
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "errors": [
    {
      "pointer": "/allocations/0/quantity",
      "code": "minimum",
      "detail": "The value must be at least 1."
    }
  ]
}
```

Purchasing should preserve the downstream Billing status, `errorCode`, safe `detail`, and `Retry-After` when propagating a `ProblemDetails` response through its gateway adapter; it must not replace a known downstream problem with a generic success-shaped result. Propagate W3C `traceparent` across every service call and retain its trace ID in the response `traceId`; downstream spans may have new span IDs, but must not start an unrelated trace. Do not expose provider-specific payloads or secrets across the ACL.

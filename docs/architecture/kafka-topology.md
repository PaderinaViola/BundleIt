# EShopService — Apache Kafka Event Topology & Data Model

This document defines the asynchronous **Bundle Purchase → Payment → License Issuance** workflow across `EShopService.Bundles`, `EShopService.Billing`, and `EShopService.Licensing` over **Apache Kafka 3.9 (KRaft mode)** (`eshop-kafka:29092` inside Docker, `localhost:9092` from host tools).

> **Architecture Goal:** Provide a strict, self-contained contract so an AI coding agent can generate identical integration event records, Kafka producers, and `BackgroundService` consumers across all three services without guessing field names, types, topics, partition keys, or error-handling rules.

---

## 1. Process Workflow Diagram (Mermaid)

```mermaid
sequenceDiagram
    autonumber
    actor Client as Client / Web UI
    participant BundlesAPI as EShopService.Bundles
    participant BundlesDB as Bundles SQL DB
    participant Kafka as Apache Kafka 3.9 (KRaft)
    participant BillingCG as EShopService.Billing<br/>(eshop-billing-cg)
    participant BillingDB as Billing SQL DB
    participant LicensingCG as EShopService.Licensing<br/>(eshop-licensing-cg)
    participant LicensingDB as Licensing SQL DB
    participant DLQ as Dead Letter Topics (*.dlq)

    Client->>BundlesAPI: POST /api/v1/purchases (Idempotency-Key)
    BundlesAPI->>BundlesDB: Save Purchase (Status = PendingPayment) + IdempotentRequest
    BundlesDB-->>BundlesAPI: COMMIT OK
    BundlesAPI->>Kafka: Produce bundles.purchase-events.v1<br/>Key = purchaseId | Event = BundlePurchasePlaced
    Kafka-->>BundlesAPI: ACK (acks=all)
    BundlesAPI-->>Client: 202 Accepted (purchaseId, correlationId)

    Note over Kafka,BillingCG: Manual offset commit (EnableAutoCommit = false)
    Kafka->>BillingCG: Consume bundles.purchase-events.v1 (Offset N)

    alt Broken JSON / Poison Pill (Non-Retriable)
        BillingCG->>DLQ: Produce bundles.purchase-events.v1.dlq<br/>(raw bytes + diagnostic x-* headers)
        DLQ-->>BillingCG: ACK (acks=all)
        BillingCG->>Kafka: Commit Offset N (unblocks partition)
    else Valid Payload — Happy Path (Payment Approved)
        BillingCG->>BillingDB: Save Payment (Captured) + ProcessedEvent(eventId)
        BillingDB-->>BillingCG: COMMIT OK
        BillingCG->>Kafka: Produce billing.payment-events.v1<br/>Key = purchaseId | Event = PaymentCompleted
        Kafka-->>BillingCG: ACK (acks=all)
        BillingCG->>Kafka: Commit Offset N

        par Independent Consumers on billing.payment-events.v1
            Kafka->>BundlesAPI: Consume (eshop-bundles-cg)
            BundlesAPI->>BundlesDB: Update Purchase = Paid + ProcessedEvent(eventId)
            BundlesDB-->>BundlesAPI: COMMIT OK
            BundlesAPI->>Kafka: Commit Offset
        and
            Kafka->>LicensingCG: Consume (eshop-licensing-cg)
            alt Happy Path — Seats Available
                LicensingCG->>LicensingDB: Issue License(s) + ProcessedEvent(eventId)
                LicensingDB-->>LicensingCG: COMMIT OK
                LicensingCG->>Kafka: Produce licensing.license-events.v1<br/>Key = purchaseId | Event = LicensesIssued
                Kafka-->>LicensingCG: ACK (acks=all)
                LicensingCG->>Kafka: Commit Offset
                Kafka->>BundlesAPI: Consume (eshop-bundles-cg)
                BundlesAPI->>BundlesDB: Update Purchase = Completed + ProcessedEvent(eventId)
                BundlesDB-->>BundlesAPI: COMMIT OK
                BundlesAPI->>Kafka: Commit Offset
            else Business Rejection — Seat Quota Exhausted (NOT DLQ)
                LicensingCG->>LicensingDB: Save IssuanceFailure + ProcessedEvent(eventId)
                LicensingDB-->>LicensingCG: COMMIT OK
                LicensingCG->>Kafka: Produce licensing.license-events.v1<br/>Key = purchaseId | Event = LicenseIssuanceFailed
                Kafka-->>LicensingCG: ACK (acks=all)
                LicensingCG->>Kafka: Commit Offset
                Kafka->>BundlesAPI: Consume (eshop-bundles-cg)
                BundlesAPI->>BundlesDB: Update Purchase = FulfillmentFailed + ProcessedEvent(eventId)
                BundlesDB-->>BundlesAPI: COMMIT OK
                BundlesAPI->>Kafka: Commit Offset
            end
        end
    else Valid Payload — Business Rejection (Card Declined, NOT DLQ)
        BillingCG->>BillingDB: Save Payment (Declined) + ProcessedEvent(eventId)
        BillingDB-->>BillingCG: COMMIT OK
        BillingCG->>Kafka: Produce billing.payment-events.v1<br/>Key = purchaseId | Event = PaymentFailed
        Kafka-->>BillingCG: ACK (acks=all)
        BillingCG->>Kafka: Commit Offset N
        Kafka->>BundlesAPI: Consume (eshop-bundles-cg)
        BundlesAPI->>BundlesDB: Update Purchase = PaymentFailed + ProcessedEvent(eventId)
        BundlesDB-->>BundlesAPI: COMMIT OK
        BundlesAPI->>Kafka: Commit Offset
    end
```

*(Note: The same Poison Pill → `.dlq` → `Commit` guard applies to every consumer group on `billing.payment-events.v1` and `licensing.license-events.v1`, not only `eshop-billing-cg`.)*

---

## 2. Service Integration Description

### Step-by-Step Flow

1. **Process Start (`Bundles`):** A client submits `POST /api/v1/purchases` with an `Idempotency-Key` header. `EShopService.Bundles` validates the request, stores the `Purchase` (`PendingPayment`) with the idempotency record in SQL Server, publishes `BundlePurchasePlaced` to `bundles.purchase-events.v1` keyed by `purchaseId`, and returns `202 Accepted` immediately (without waiting for payment settlement or license generation).
2. **Payment Processing (`Billing`):** `eshop-billing-cg` consumes `BundlePurchasePlaced`. It executes payment authorization using the frozen amount, currency, and gateway token inside the event payload (no HTTP callback to `Bundles`), persists the `Payment` record and the consumed `eventId` in `BillingDbContext`, emits either `PaymentCompleted` or `PaymentFailed` to `billing.payment-events.v1` keyed by `purchaseId`, and **only then** calls manual `_consumer.Commit(result)`.
3. **Parallel Fan-Out (`Bundles` & `Licensing`):** Both `eshop-bundles-cg` and `eshop-licensing-cg` independently consume `billing.payment-events.v1`:
   - `EShopService.Bundles` updates purchase status to `Paid` (or `PaymentFailed`) and stores `eventId` before committing its offset.
   - `EShopService.Licensing` reacts only to `PaymentCompleted`: it provisions license keys per SKU inside the frozen `items` snapshot, saves the licenses and `eventId` in `LicensingDbContext`, emits `LicensesIssued` (or business failure `LicenseIssuanceFailed`) to `licensing.license-events.v1` keyed by `purchaseId`, and then calls manual `Commit()`.
4. **Final State (`Bundles`):** `eshop-bundles-cg` consumes `licensing.license-events.v1`, marks the purchase `Completed` (or `FulfillmentFailed` so manual review/refund compensation can trigger), saves `eventId` in `BundlesDbContext`, and calls manual `Commit()`.

### Why Events Instead of Synchronous HTTP?

- **No Temporal Coupling:** If `Billing` or `Licensing` restarts during a traffic spike, `Bundles` still accepts purchases in milliseconds and returns `202 Accepted`; messages remain buffered in Kafka's durable commit log until consumers recover.
- **No Cascading Failures or Latency Chains:** A slow external payment gateway or license pool check does not exhaust `Bundles` HTTP worker threads.
- **Dependency Inversion & Replay:** Future services (such as `Notifications` or `Analytics`) can subscribe to `bundles.purchase-events.v1` and `billing.payment-events.v1` with a new `group.id` (even starting from `Offset = 0` to rebuild projections) without modifying or redeploying `Bundles`, `Billing`, or `Licensing`.
- **Self-Contained Snapshots:** Every event carries frozen prices, currency, SKUs, and buyer email so consumers never hit the producer back with HTTP `GET` callbacks ("Callback Storm").
- **Why Kafka over RabbitMQ:** Multiple independent consumer groups need the same business facts with ordered per-purchase processing (`Key = purchaseId`) and replay capability from the append-only commit log.
- **Dual-Write Note (Lab 8 Readiness):** Calling `SaveChangesAsync()` and then `ProduceAsync()` directly introduces a dual-write window. In Lab 8, producers should move to the **Transactional Outbox** pattern (`OutboxMessages` written in the same SQL transaction), while consumers keep the `eventId` **Inbox** deduplication table already shown above.

### What Each Consumer Persists Before Manual `Commit()`

| Consumer Group (`group.id`) | Consumed Topics | Saved to Local DB **Before** `Commit()` |
| :--- | :--- | :--- |
| `eshop-billing-cg` | `bundles.purchase-events.v1` | `Payment` aggregate (`Captured` or `Declined`) + `ProcessedEvent(eventId)` in `EShopBillingDb` |
| `eshop-licensing-cg` | `billing.payment-events.v1` | Issued `License` rows (or `IssuanceFailure` record) + `ProcessedEvent(eventId)` in `EShopLicensingDb` |
| `eshop-bundles-cg` | `billing.payment-events.v1`, `licensing.license-events.v1` | Updated `Purchase.Status` (`Paid` / `PaymentFailed` / `Completed` / `FulfillmentFailed`) + `ProcessedEvent(eventId)` in `EShopBundlesDb` |

### Kafka Topic Topology Table

| Topic | Producer | Partition Key | Consumer Groups (`group.id`) | `.dlq` Topic & Error Handling |
| :--- | :--- | :--- | :--- | :--- |
| `bundles.purchase-events.v1` | `EShopService.Bundles` | `purchaseId` (`Guid`) | `eshop-billing-cg` *(future: `eshop-analytics-cg`)* | `bundles.purchase-events.v1.dlq` — 0 retries on `JsonException` / invalid schema; produce raw bytes + `x-*` headers with `acks=all`, then `Commit()`. Retention: 30d + alert. |
| `billing.payment-events.v1` | `EShopService.Billing` | `purchaseId` (`Guid`) | `eshop-bundles-cg`, `eshop-licensing-cg` | `billing.payment-events.v1.dlq` — 0 retries on deserialization/validation errors; publish `PaymentFailed` (NOT DLQ) for card declines. Retention: 30d + alert. |
| `licensing.license-events.v1` | `EShopService.Licensing` | `purchaseId` (`Guid`) | `eshop-bundles-cg` | `licensing.license-events.v1.dlq` — 0 retries on deserialization/validation errors; publish `LicenseIssuanceFailed` (NOT DLQ) for quota rejections. Retention: 30d + alert. |
| `bundles.bundle-snapshots.v1` *(optional read cache)* | `EShopService.Bundles` | `bundleId` (`Guid`) | `eshop-licensing-catalog-cache-cg` | `bundles.bundle-snapshots.v1.dlq` — uses `cleanup.policy=compact` (`delete.retention.ms=86400000`); delete removed bundles with Kafka tombstone `Value = null`. |

**Topic Configuration Defaults:**
- **Event streams (`*-events.v1`):** Partitions: `3` (Dev) / `12` (Prod); `cleanup.policy = delete`; retention: `14d` (`bundles`, `licensing`) / `30d` (`billing`).
- **Durability (Prod):** `acks = all`, `replication.factor = 3`, `min.insync.replicas = 2`, `enable.idempotence = true`, `unclean.leader.election.enable = false`. *(Local single-node Docker Compose overrides RF and min.ISR to `1`.)*
- **Future option:** Enable Tiered Storage (KIP-405) only on long-retention audit streams (`*-events.v1` with `delete`), never on `compact` snapshot topics.
- **Required Kafka Headers:**
  - Business messages: `correlation-id`, `event-type`, `schema-version` (`"1"`).
  - DLQ messages (in addition to preserving original `Key` and raw `Value`): `x-original-topic`, `x-original-partition`, `x-original-offset`, `x-consumer-group`, `x-exception-type`, `x-exception-message`, `x-failed-at-utc`, `correlation-id`.

---

## 3. Complete Data, Event & Rule Model for the AI Agent

### 3.1 C# Integration Event Contracts (`sealed record`, NO `*_DTO` suffix)

> These contracts contain **no EF Core types and no `*_DTO` suffix** so `CleanArchitectureGuardTests` (`Rule1`, `Rule5`) stay green. JSON uses camelCase (`JsonSerializerDefaults.Web`) and UTF-8 strings.

```csharp
namespace EShopService.Contracts.Events; // Copy/duplicate per bounded context to preserve service isolation (FF-05)

public sealed record PurchaseBundleItemSnapshot(
    Guid BundleId,
    string BundleCode,
    string BundleTitleSnapshot,
    int Quantity,
    decimal UnitPriceSnapshot,
    IReadOnlyList<string> ProductSkus);

public sealed record IssuedLicenseSnapshot(
    Guid LicenseId,
    Guid BundleId,
    string ProductSku,
    string LicenseKeyMasked,
    DateTimeOffset? ExpiresAtUtc);

// 1. Success Event — Topic: bundles.purchase-events.v1 | Partition Key: PurchaseId
public sealed record BundlePurchasePlacedIntegrationEvent(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId,
    string PartitionKey,
    Guid PurchaseId,
    Guid BuyerId,
    string BuyerEmailSnapshot,
    decimal TotalAmount,
    string Currency,
    string PaymentMethodToken, // Tokenized gateway reference, never raw card PAN
    IReadOnlyList<PurchaseBundleItemSnapshot> Items);

// 2. Success Event — Topic: billing.payment-events.v1 | Partition Key: PurchaseId
public sealed record PaymentCompletedIntegrationEvent(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId,
    string PartitionKey,
    Guid PaymentId,
    Guid PurchaseId,
    Guid BuyerId,
    string BuyerEmailSnapshot,
    decimal AmountCharged,
    string Currency,
    string ProviderReference,
    IReadOnlyList<PurchaseBundleItemSnapshot> Items);

// 3. Business Failure Event — Topic: billing.payment-events.v1 | Partition Key: PurchaseId
public sealed record PaymentFailedIntegrationEvent(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId,
    string PartitionKey,
    Guid PaymentId,
    Guid PurchaseId,
    Guid BuyerId,
    decimal AttemptedAmount,
    string Currency,
    string FailureCode,
    string FailureReason,
    bool IsRetriable);

// 4. Success Event — Topic: licensing.license-events.v1 | Partition Key: PurchaseId
public sealed record LicensesIssuedIntegrationEvent(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId,
    string PartitionKey,
    Guid PurchaseId,
    Guid PaymentId,
    Guid BuyerId,
    IReadOnlyList<IssuedLicenseSnapshot> Licenses);

// 5. Business Failure Event — Topic: licensing.license-events.v1 | Partition Key: PurchaseId
public sealed record LicenseIssuanceFailedIntegrationEvent(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId,
    string PartitionKey,
    Guid PurchaseId,
    Guid PaymentId,
    Guid BuyerId,
    string FailedProductSku,
    string FailureCode,
    string FailureReason);
```

### 3.2 Sample JSON Payloads

#### `BundlePurchasePlaced` (`bundles.purchase-events.v1`, `Key = "7c9e6679-7425-40de-944b-e07fc1f90ae7"`)

```json
{
  "eventId": "019b3c10-1a2b-7c3d-8e4f-100000000001",
  "eventType": "eshop.bundles.purchase-placed.v1",
  "occurredOnUtc": "2026-12-20T17:30:00.120Z",
  "correlationId": "corr-pur-9042-a1b2",
  "partitionKey": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "purchaseId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "buyerId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "buyerEmailSnapshot": "buyer@eshop.local",
  "totalAmount": 349.00,
  "currency": "PLN",
  "paymentMethodToken": "tok_visa_eshop_9981",
  "items": [
    {
      "bundleId": "550e8400-e29b-41d4-a716-446655440000",
      "bundleCode": "BND-DEV-PRO",
      "bundleTitleSnapshot": "Developer Pro Bundle",
      "quantity": 1,
      "unitPriceSnapshot": 349.00,
      "productSkus": ["SKU-IDE-PRO", "SKU-CLOUD-PACK"]
    }
  ]
}
```

#### `PaymentCompleted` (`billing.payment-events.v1`, `Key = "7c9e6679-7425-40de-944b-e07fc1f90ae7"`)

```json
{
  "eventId": "019b3c10-2b3c-7d4e-9f50-200000000002",
  "eventType": "eshop.billing.payment-completed.v1",
  "occurredOnUtc": "2026-12-20T17:30:01.485Z",
  "correlationId": "corr-pur-9042-a1b2",
  "partitionKey": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "paymentId": "c4f1d2a0-91b8-4c55-8a3e-1209ab45cd67",
  "purchaseId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "buyerId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "buyerEmailSnapshot": "buyer@eshop.local",
  "amountCharged": 349.00,
  "currency": "PLN",
  "providerReference": "ch_8f2a9c11d4e7",
  "items": [
    {
      "bundleId": "550e8400-e29b-41d4-a716-446655440000",
      "bundleCode": "BND-DEV-PRO",
      "bundleTitleSnapshot": "Developer Pro Bundle",
      "quantity": 1,
      "unitPriceSnapshot": 349.00,
      "productSkus": ["SKU-IDE-PRO", "SKU-CLOUD-PACK"]
    }
  ]
}
```

#### `PaymentFailed` (`billing.payment-events.v1`, `Key = "7c9e6679-7425-40de-944b-e07fc1f90ae7"` — Business Failure)

```json
{
  "eventId": "019b3c10-3c4d-7e5f-8061-300000000003",
  "eventType": "eshop.billing.payment-failed.v1",
  "occurredOnUtc": "2026-12-20T17:30:01.610Z",
  "correlationId": "corr-pur-9042-a1b2",
  "partitionKey": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "paymentId": "d9e2a1b4-82c9-4f66-9b4f-2310bc56de78",
  "purchaseId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "buyerId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "attemptedAmount": 349.00,
  "currency": "PLN",
  "failureCode": "payment_declined_by_provider",
  "failureReason": "Issuing bank declined the payment authorization.",
  "isRetriable": false
}
```

#### `LicensesIssued` (`licensing.license-events.v1`, `Key = "7c9e6679-7425-40de-944b-e07fc1f90ae7"`)

```json
{
  "eventId": "019b3c10-4d5e-7f60-9172-400000000004",
  "eventType": "eshop.licensing.licenses-issued.v1",
  "occurredOnUtc": "2026-12-20T17:30:02.040Z",
  "correlationId": "corr-pur-9042-a1b2",
  "partitionKey": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "purchaseId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "paymentId": "c4f1d2a0-91b8-4c55-8a3e-1209ab45cd67",
  "buyerId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "licenses": [
    {
      "licenseId": "8a1b2c3d-4e5f-4071-8293-600000000001",
      "bundleId": "550e8400-e29b-41d4-a716-446655440000",
      "productSku": "SKU-IDE-PRO",
      "licenseKeyMasked": "ESHOP-****-****-9A2F",
      "expiresAtUtc": "2027-12-20T17:30:02.040Z"
    },
    {
      "licenseId": "8a1b2c3d-4e5f-4071-8293-600000000002",
      "bundleId": "550e8400-e29b-41d4-a716-446655440000",
      "productSku": "SKU-CLOUD-PACK",
      "licenseKeyMasked": "ESHOP-****-****-4C7D",
      "expiresAtUtc": null
    }
  ]
}
```

#### `LicenseIssuanceFailed` (`licensing.license-events.v1`, `Key = "7c9e6679-7425-40de-944b-e07fc1f90ae7"` — Business Failure)

```json
{
  "eventId": "019b3c10-5e6f-7071-a283-500000000005",
  "eventType": "eshop.licensing.license-issuance-failed.v1",
  "occurredOnUtc": "2026-12-20T17:30:02.115Z",
  "correlationId": "corr-pur-9042-a1b2",
  "partitionKey": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "purchaseId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "paymentId": "c4f1d2a0-91b8-4c55-8a3e-1209ab45cd67",
  "buyerId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "failedProductSku": "SKU-IDE-PRO",
  "failureCode": "licensing.seat_quota_exhausted",
  "failureReason": "No seats remain in the active enterprise license pool for SKU-IDE-PRO."
}
```

### 3.3 Mandatory Implementation Rules for the AI Agent

1. **Always set `Message.Key` = Partition Key:** Set `Key = integrationEvent.PartitionKey` (the aggregate ID `PurchaseId`, or `BundleId` for compacted snapshots) — never `null` and never a random `EventId`. Configure producers with `Acks = Acks.All` and `EnableIdempotence = true`.
2. **Manual Commit Only After Persistence:** Configure consumers with `EnableAutoCommit = false`, `EnableAutoOffsetStore = false`, and `PartitionAssignmentStrategy = PartitionAssignmentStrategy.CooperativeSticky`. Call `_consumer.Commit(result)` **only after** `SaveChangesAsync()` succeeds (and skip already-recorded `eventId` values for idempotent at-least-once handling).
3. **Fresh DI Scope per Message:** In every `BackgroundService` consumer loop, open a new scope per consumed message (`await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();`) before resolving `DbContext`, repositories, or handlers. Keep all Infrastructure Kafka producers/consumers `internal sealed` (`CleanArchitectureGuardTests` Rule 4).
4. **Route Deserialization / Schema Errors to `.dlq`:** On non-retriable failures (`JsonException`, empty required `Guid`, invalid negative amounts/quantities), perform 0 retries, `await _dlqProducer.ProduceAsync(...)` the original `Key` and raw bytes with the `x-*` diagnostic headers to `<topic>.dlq` (`acks = all`), and commit the main offset **only after** the DLQ write succeeds. Business rejections (`PaymentFailed`, `LicenseIssuanceFailed`) publish domain/integration failure events and must **never** be sent to `.dlq`.
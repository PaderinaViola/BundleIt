# Strategic Domain Design: Subdomain Classification, Context Map, and Anti-Corruption Layer

**Project:** BundleIt (implemented in solution `EShopService`, `.NET 10`) — a worldwide one-time-purchase platform for themed bundles of digital items (illustrations, brush sets, tutorials, music samples).
**Scope:** Task 1 (Stages 1–3) — Strategic DDD analysis aligned with the Event Storming board, Lab 2 tactical domain models (`stateDiagram-purchase.md` and `aggregates-and-invariants.md`), and the current codebase structure (`src/Services/<Context>/...`).

---

## Stage 1: Subdomain Classification and Bounded Context Canvas

### 1.1 Subdomain Classification Matrix

All five Bounded Contexts from the Event Storming board are classified below according to their strategic business impact, Lab 2 aggregates, and target internal microarchitecture (following Khononov's Subdomain–Microarchitecture matrix from Lecture 4).

> **Codebase & Naming Alignment:**
> - On the initial Event Storming board, the purchasing context was named **Subscriptions** (reflecting ongoing updates to active seasonal bundles). In Lab 2, this was refined to **Purchasing** (`Purchase`, `Cart`, `Buyer`) to reflect one-time purchases with permanent access.
> - In the current `EShopService` repository (`EShopService.sln`, `net10.0`), the `Billing` module (`src/Services/Billing/EShopService.Billing.Application`, `EShopService.Billing.Presentation`) already establishes the modular boundary for **Billing / Payouts**. The remaining contexts follow the same `src/Services/<Context>/` structure.

| Context | Classification | Main aggregates (from Lab 2) | Business justification | Module microarchitecture |
|---|---|---|---|---|
| **Purchasing** *(ES: Subscriptions)* | **Core** | `Purchase` *(pivotal)*, `Cart` (with `CartLine`), `Buyer` | BundleIt differentiates itself from commodity digital storefronts by combining one-time global bundle purchases with dual licensing (`Personal` vs. `Commercial`) and a usage-aware 14-day refund policy (`ViewCount == 0` for Personal; `DownloadCount == 0` for Commercial), which builds buyer trust while protecting creators against digital piracy. | **Rich Domain Model + Hexagonal / Clean Architecture** — Isolates the complex `Purchase` state machine, Strategy-based refund eligibility rules (`IRefundEligibilityPolicy`), and multi-currency cart invariants from HTTP controllers and EF Core persistence. |
| **Catalogue / Bundles** | **Core** | `Bundle` (with `BundleItem`), `Artist`, `Series` (via `SeriesId`) | Rather than selling isolated individual assets like traditional stock marketplaces, BundleIt creates a competitive market advantage through curated, growing themed collections ("playlists" and multi-part `Series`), co-op creator collaborations, and archival locks that keep previously purchased seasons permanently accessible. | **Rich Domain Model + Hexagonal / Clean Architecture** — Encapsulates `Bundle` publication lifecycle rules, archival constraints (`BundleArchivedException`), pricing invariants (`Commercial >= Personal`), and `ArtFile` validation inside pure domain objects. |
| **Licensing / Copyright Protection** | **Supporting** | `Report`, `LicensePolicy` *(domain policy / watermark specification)* | Creator retention depends on BundleIt' anti-AI-training commitment, automatic watermarking of licensed downloads, and copyright takedown workflows; these rules directly support our core creator value proposition without constituting a standalone commercial product. | **Rich Domain Model + Hexagonal / Clean Architecture** — Models license boundary enforcement (`Personal` view-only vs. `Commercial` download) and copyright infringement report workflows cleanly without infrastructure coupling. |
| **Content Library** | **Supporting** | `AccessRight`, `UsageRecord` (producing `UsageSummary`) | Guarantees permanent buyer access to purchased bundles (including newly added items in active bundles and archived seasons) while recording item opens and downloads required by the Core refund eligibility policy. | **Event Sourcing + CQRS** — Captures item view and download events as an immutable audit stream (`UsageRecord`) that feeds fast read projections (`Subscriber's library` and `UsageSummary`) via `.AsNoTracking()` queries. |
| **Billing / Payouts** *(Code: `EShopService.Billing`)* | **Generic** | `Payment` (with `Refund`), `Payout`, `Invoice` | Multi-currency payment capture, tax-compliant invoicing (`BillingDetails`, `TaxId`), and artist payout disbursements solve standard global marketplace financial problems that are commodity capabilities provided by external payment and banking rails. | **Transaction Script / Active Record** — Orchestrates straightforward ledger entries, invoice formatting, and external payment/payout gateway calls without complex domain state machines. |

---

### 1.2 Bounded Context Canvas: `Purchasing` (Core Subdomain)

| Canvas Section | Specification |
|---|---|
| **Name & Purpose** | **Purchasing** *(Event Storming: Subscriptions)* — Manages the buyer's pre-checkout shopping `Cart`, converts checked-out lines into independent per-bundle `Purchase` lifecycles, enforces payment deadlines and immutable `PriceSnapshot` values, and adjudicates license-specific refund requests. |
| **Strategic Classification** | **Core Subdomain** — Directly executes BundleIt' primary revenue-generating and trust-building differentiator (one-time bundle checkout with usage-verified refund protection). Implemented with **Rich Domain Model + Hexagonal / Clean Architecture** (`EShopService.Purchasing.Domain`, `.Application`, `.Infrastructure`, `.Presentation`). |
| **Ubiquitous Language Glossary** | **1. Purchase:** The pivotal aggregate representing one checked-out cart line (one `BuyerId`, one `BundleId`, one `LicenseType`, one `Quantity`) with an independent lifecycle (`Pending` $\rightarrow$ `Paid` $\rightarrow$ `AccessGranted` $\rightarrow$ `Completed` or `Refunded` / `Cancelled`).<br>**2. Cart:** A buyer's temporary pre-checkout basket holding `CartLine` entities up to a maximum total of 25 items in a single currency.<br>**3. LicenseType:** Closed domain enum distinguishing `Personal` (view-only inside the app, quantity strictly 1) from `Commercial` (view plus original file download, requires `BillingDetails`).<br>**4. PriceSnapshot:** Immutable `Money` value captured at `StartPurchase` (`unitPrice * quantity`) so future bundle price changes never affect an in-flight or completed purchase.<br>**5. PaymentDeadline:** UTC time window (`StartsAt`, `ExpiresAt`, default 1 hour, allowed 15 min–24 h) within which `ConfirmPayment` must arrive before automatic cancellation.<br>**6. RefundWindow:** 14-day period following `AccessGrantedAt` during which a buyer may submit at most one `RequestRefund` command.<br>**7. UsageSummary:** Immutable value object (`ViewCount`, `DownloadCount`, `WasOpened`, `WasDownloaded`) supplied from `Content Library` to evaluate refund eligibility. |
| **Business Rules & Invariants (from Lab 2)** | - **Rule 1 (`PaymentAmountMismatchException`):** `ConfirmPayment` succeeds only if `paid == PriceSnapshot` (exact amount and ISO 4217 currency).<br>- **Rule 2 (`PaymentDeadlineExceededException`):** `ConfirmPayment` is rejected if `now > Deadline.ExpiresAt`.<br>- **Rule 3 (`PurchaseNotPayableException`):** Only a `Pending` purchase can accept payment (never `Cancelled`, `Paid`, or `Refunded`).<br>- **Rule 4 (`BusinessBuyerTaxIdRequiredException`):** A `Commercial` purchase requires valid `BillingDetails` whose `CountryCode` matches `TaxId.CountryCode`.<br>- **Rule 5 (`PaidPurchaseCancellationException`):** An `AccessGranted` purchase cannot be cancelled directly; it can only exit via the refund workflow.<br>- **Rule 6 (`RefundWindowClosedException` / `RefundAlreadyRequestedException`):** Refunds can be requested only within 14 days of `AccessGrantedAt` and with no open refund request.<br>- **Rule 7 (`RefundNotEligibleException`):** `PersonalRefundPolicy` approves only if `!usage.WasOpened` (`ViewCount == 0`); `CommercialRefundPolicy` approves only if `!usage.WasDownloaded` (`DownloadCount == 0`).<br>- **Rules 13–16 (`Cart` invariants):** Max 25 total items per cart (`CartLimitExceededException`), `Personal` line quantity fixed at 1 (`InvalidQuantityException`), single currency per cart (`CartCurrencyMismatchException`), and no edits after checkout (`CartAlreadyCheckedOutException`). |
| **Incoming Commands & Queries** | **Commands:** `AddCartLineCommand`, `CheckoutCartCommand`, `StartPurchaseCommand`, `RegisterFailedPaymentCommand`, `ConfirmPaymentCommand`, `CancelUnpaidPurchaseCommand`, `GrantAccessCommand`, `RequestRefundCommand`, `ApproveRefundCommand`, `RejectRefundCommand`, `CloseRefundWindowCommand`.<br>**Queries (CQRS Read Path):** `GetCartSummaryQuery`, `GetPurchaseDetailsQuery`, `GetBuyerPurchaseHistoryQuery`. |
| **Outgoing Domain Events** | `CartCheckedOut`, `PurchaseStarted`, `PaymentAttemptFailed`, `PurchasePaid`, `PurchaseCancelled`, `AccessGranted`, `RefundRequested`, `RefundApproved`, `RefundRejected`, `RefundWindowClosed`. |
| **Dependencies** | **Upstream Contexts:** `Catalogue / Bundles` (verifies bundle publication status, offered `LicenseType` options, and current unit `Money` price at checkout), `Content Library` (provides `UsageSummary` read projection during refund evaluation).<br>**Downstream Consumers:** `Content Library` (grants/revokes `AccessRight` on `PurchasePaid` / `RefundApproved`), `Billing / Payouts` (captures payment, processes refund disbursement, issues commercial `Invoice`), `Email / Notification Service` (sends receipts and refund decisions).<br>**Shared Kernel:** `BundleIt.SharedKernel` (`Money`, `Quantity`, `LicenseType`, strongly typed IDs). |

---

## Stage 2: Context Map Diagram and Relationship Rationale

### 2.1 System Context Map (Mermaid Flowchart)

The diagram below depicts all five Bounded Contexts, the `Shared Kernel`, and the four external systems from the Event Storming board. Every edge specifies the dependency direction (`Upstream [U]` $\rightarrow$ `Downstream [D]`) and one of **six distinct DDD integration patterns**.

```mermaid
flowchart LR
    %% Bounded Contexts
    SK["Shared Kernel<br/>(Money, Quantity, LicenseType, Typed IDs)"]
    CAT["Catalogue / Bundles<br/>[Core]"]
    PUR["Purchasing<br/>[Core]"]
    LIB["Content Library<br/>[Supporting]"]
    LIC["Licensing / Copyright Protection<br/>[Supporting]"]
    BIL["Billing / Payouts<br/>[Generic]"]

    %% External Systems (from Event Storming board)
    EXT_PAY[("Payment Gateway<br/>[External System]")]
    EXT_POUT[("Payout Provider<br/>[External System]")]
    EXT_FS[("File Storage (S3/Blob)<br/>[External System]")]
    EXT_MAIL[("Email / Notification Service<br/>[External System]")]

    %% 1. Shared Kernel relationships
    SK <-->|"Shared Kernel"| PUR
    SK <-->|"Shared Kernel"| CAT
    SK <-->|"Shared Kernel"| BIL
    SK <-->|"Shared Kernel"| LIB

    %% 2. Customer-Supplier
    CAT -->|"[U] Customer-Supplier [D]"| PUR

    %% 3. Open Host Service + Published Language
    PUR -->|"[U] OHS + Published Language [D]"| LIB
    PUR -->|"[U] OHS + Published Language [D]"| BIL
    PUR -->|"[U] OHS + Published Language [D]"| EXT_MAIL
    CAT -->|"[U] OHS + Published Language [D]"| LIB

    %% 4. Partnership
    LIC <-->|"[U/D] Partnership [U/D]"| LIB

    %% 5. Anti-Corruption Layer (ACL)
    EXT_PAY -->|"[U] Anti-Corruption Layer (ACL) [D]"| BIL
    EXT_POUT -->|"[U] Anti-Corruption Layer (ACL) [D]"| BIL

    %% 6. Conformist
    EXT_FS -->|"[U] Conformist [D]"| LIB
    EXT_FS -->|"[U] Conformist [D]"| CAT

    %% 7. Separate Ways (explicitly decoupled)
    CAT -.-x|"Separate Ways (no direct coupling)"| BIL
```

### 2.2 Shared Kernel Explicit Boundary Specification

To prevent the `Shared Kernel` from degenerating into a coupled monolith (Lecture 4, Slide 8), its assembly (`BundleIt.SharedKernel`) is strictly governed by architectural fitness tests and may contain **only** small, immutable, dependency-free primitives:

- **Value Objects:** `Money` (with `CurrencyCatalog`), `Quantity`, `UsageSummary`.
- **Closed Domain Enums:** `LicenseType` (`Personal = 1`, `Commercial = 2`).
- **Strongly Typed Identifiers (`readonly record struct`):** `ArtistId`, `BuyerId`, `BundleId`, `BundleItemId`, `SeriesId`, `PurchaseId`, `PaymentId`, `RefundId`, `AccessRightId`, `PayoutId`, `InvoiceId`.
- **Explicitly Excluded:** No entities or aggregates (`Purchase`, `Bundle`, `Cart`, `Payment`, `AccessRight`), no EF Core `DbContext` mappings, and no external SDK DTOs.

### 2.3 Relationship Rationale Table

| Upstream `[U]` $\rightarrow$ Downstream `[D]` | Pattern | Who dictates the model? | Why this pattern was chosen | Main architectural risk |
|---|---|---|---|---|
| `Shared Kernel` $\leftrightarrow$ `Purchasing`, `Catalogue`, `Billing`, `Content Library` | **Shared Kernel** | Jointly agreed core domain team | Eliminates primitive obsession (`decimal`, `Guid`) across module contracts so `Money` currency safety and strongly typed IDs are enforced at compile time everywhere. | Accidental bloat if developers add mutable entities or service-specific DTOs, creating release coupling. |
| `Catalogue / Bundles [U]` $\rightarrow$ `Purchasing [D]` | **Customer–Supplier** | Upstream (`Catalogue`), prioritizing Downstream (`Purchasing`) checkout needs | `Purchasing` needs reliable read contracts for bundle publication status, `Personal`/`Commercial` pricing, and `Series` metadata during checkout, while `Catalogue` owns bundle authoring. | Upstream roadmap delays could bottleneck new checkout features if contract changes are not coordinated. |
| `Purchasing [U]` $\rightarrow$ `Content Library [D]` | **Open Host Service (OHS) + Published Language** | Upstream (`Purchasing`) via versioned AsyncAPI/OpenAPI events | `Purchasing` publishes stable, canonical domain events (`PurchasePaid`, `RefundApproved`) that trigger asynchronous `AccessRight` provisioning and revocation without coupling `Purchasing` to storage mechanics. | High discipline required to maintain backward compatibility and schema versioning (`v1` $\rightarrow$ `v2`) for published events. |
| `Purchasing [U]` $\rightarrow$ `Billing / Payouts [D]` | **Open Host Service (OHS) + Published Language** | Upstream (`Purchasing`) via versioned REST/event contracts | Decouples core checkout and refund state transitions from generic payment capture, refund disbursement, and `Invoice` generation. | Contract versioning overhead and eventual consistency handling if downstream `Billing` processing lags. |
| `Catalogue / Bundles [U]` $\rightarrow$ `Content Library [D]` | **Open Host Service (OHS) + Published Language** | Upstream (`Catalogue`) via published events (`BundleItemAdded`, `BundleArchived`) | Enables the automatic policy *"unlock new items for existing members"* when an artist adds items to an active bundle without direct database sharing. | Event ordering and idempotency must be guaranteed when multiple items are added rapidly to a bundle. |
| `Licensing / Copyright Protection` $\leftrightarrow$ `Content Library` | **Partnership** | Both contexts jointly | Watermark injection on licensed downloads (`Automatic watermark on every licensed download`) and immediate file access suspension upon valid copyright `Report` require tightly coordinated workflows and shared security invariants. | Coordination overhead and synchronized deployment planning when watermark or takedown rules evolve. |
| `Payment Gateway [U]` $\rightarrow$ `Billing / Payouts [D]` | **Anti-Corruption Layer (ACL)** | External provider (`Payment Gateway`) dictates wire protocol; `Billing` translates at boundary | Protects our domain from provider-specific minor-unit integers, snake_case status strings, and raw gateway error codes by translating them into `Money`, `PaymentId`, and domain exceptions. | Ongoing maintenance cost of the translator and adapter whenever the external gateway upgrades its API version. |
| `Payout Provider [U]` $\rightarrow$ `Billing / Payouts [D]` | **Anti-Corruption Layer (ACL)** | External provider (`Payout Provider`) dictates wire protocol; `Billing` translates at boundary | Isolates artist disbursement (`Payout`) from external banking/transfer schemas, IBAN/routing formats, and settlement failure codes. | Translation layer maintenance and thorough contract/chaos testing needed for payout failure edge cases. |
| `File Storage [U]` $\rightarrow$ `Content Library [D]` & `Catalogue [D]` | **Conformist** | External cloud storage provider (e.g., S3 / Azure Blob SDK) | Object storage primitives (buckets, signed URLs, byte streams) are a well-standardized technical commodity; building a custom domain language around blob upload mechanics adds zero business value. | Direct dependency on the cloud storage SDK's signed-URL and stream abstractions inside infrastructure adapters. |
| `Purchasing [U]` $\rightarrow$ `Email / Notification Service [D]` | **Open Host Service (OHS) + Published Language** | Upstream (`Purchasing`) via published events | Transactional emails (purchase confirmation, payment deadline reminder, refund status) react purely to published domain events without needing custom translations. | Delivery failures in the external email provider must be isolated so they never roll back core purchase transactions. |
| `Catalogue / Bundles` $\leftrightarrow$ `Billing / Payouts` | **Separate Ways** | No shared model (independent) | Artist earnings projections are built asynchronously from `PurchasePaid` and `Payout` events; direct integration between `Catalogue` authoring and `Billing` ledgers is unnecessary and would create harmful coupling. | Slight eventual consistency delay in displaying updated artist earnings on the artist dashboard. |

---

## Stage 3: Anti-Corruption Layer (ACL) Specification

### 3.1 Selected Integration & Architectural Rationale

We place an **Anti-Corruption Layer (ACL)** on the boundary between the external **`Payment Gateway` [U]** and our **`Billing / Payouts` [D]** context (which in turn serves `Purchasing` via `IPaymentGatewayPort`).

External payment processors (such as Stripe or Adyen) expose an **alien model**:
- Monetary amounts are transmitted as `long` integers in minor currency units (e.g., `8000` instead of `80.00 EUR`, or `8000` for `8000 JPY` where minor unit exponent is `0`), paired with lowercase currency codes (`"eur"`).
- Transaction outcomes and decline reasons use provider-specific strings (`"requires_payment_method"`, `"intent_expired"`, `"amount_received_mismatch"`).
- Allowing these primitives into our domain would violate **Invariant #1 (`PaymentAmountMismatchException`)**, **Invariant #2 (`PaymentDeadlineExceededException`)**, and corrupt our `Money` Value Object rules.

### 3.2 ACL Flow Diagram (Happy Path and Error Path)

```mermaid
sequenceDiagram
    autonumber
    participant App as Billing Application Handler<br/>(CapturePaymentHandler)
    participant Port as IPaymentGatewayPort<br/>(Domain Port)
    participant ACL as PaymentGatewayAclFacade<br/>(ACL Boundary)
    participant Trans as PaymentGatewayTranslator<br/>(Translator)
    participant Adapt as StripePaymentHttpAdapter<br/>(Communication Adapter)
    participant Ext as External Payment Gateway<br/>(Stripe API)

    App->>Port: CapturePaymentAsync(purchaseId, Money(80.00, "EUR"), idempotencyKey, ct)
    activate Port
    Port->>ACL: CapturePaymentAsync(...)
    activate ACL
    ACL->>Trans: ToGatewayChargeRequest(purchaseId, amount, idempotencyKey)
    Trans-->>ACL: GatewayChargeRequest_DTO(amount: 8000, currency: "eur", metadata: {purchase_id})
    ACL->>Adapt: PostChargeAsync(requestDto, ct)
    activate Adapt
    Adapt->>Ext: POST /v1/payment_intents (Idempotency-Key)

    alt Happy Path: HTTP 200 OK ("succeeded")
        Ext-->>Adapt: 200 OK { id: "pi_3Qx9...", status: "succeeded", amount_received: 8000, currency: "eur" }
        Adapt-->>ACL: GatewayChargeResponse_DTO
        ACL->>Trans: ToDomainReceipt(responseDto)
        Trans-->>ACL: PaymentReceipt(PaymentId, Money(80.00, "EUR"), PaidAtUtc)
        ACL-->>Port: PaymentReceipt
        Port-->>App: PaymentReceipt
    else Business Error: HTTP 402 / 422 (Foreign Error Code)
        Ext-->>Adapt: 402 Payment Required { error: { code: "amount_received_mismatch", decline_code: "..." } }
        Adapt-->>ACL: GatewayError_DTO(code: "amount_received_mismatch")
        ACL->>Trans: ToDomainException(errorDto, purchaseId, expectedAmount)
        Trans-->>ACL: PaymentAmountMismatchException (or PaymentDeadlineExceededException)
    else Transport Error: HTTP 502 / 503 / 504 or TimeoutException
        Adapt-->>ACL: PaymentGatewayUnavailableException
        Note over Adapt: Adapter handles transient transport failures; translator is not involved
        ACL-->>Port: throws DomainException
        Port-->>App: throws DomainException (caught by RFC 9457 ProblemDetails handler)
    end
    deactivate Adapt
    deactivate ACL
    deactivate Port
```

### 3.3 Domain Port C# Interface Signature

The current application port is defined in `EShopService.Billing.Application.Ports`. It is expressed strictly in our Ubiquitous Language using domain Value Objects and strongly typed identifiers, with zero references to HTTP clients or external SDK DTOs:

```csharp
namespace EShopService.Billing.Application.Ports;

using EShopService.Billing.Domain.ValueObjects;

public sealed record PaymentReceipt(
    PaymentId PaymentId,
    PurchaseId PurchaseId,
    Money CapturedAmount,
    DateTimeOffset ProcessedAtUtc);

public sealed record RefundReceipt(
    RefundId RefundId,
    PaymentId OriginalPaymentId,
    Money RefundedAmount,
    DateTimeOffset RefundedAtUtc);

/// <summary>
/// Outbound Domain Port protecting Billing and Purchasing from external payment gateway models.
/// </summary>
public interface IPaymentGatewayPort
{
    Task<PaymentReceipt> CapturePaymentAsync(
        PurchaseId purchaseId,
        Money expectedAmount,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<RefundReceipt> IssueRefundAsync(
        PaymentId paymentId,
        PurchaseId purchaseId,
        Money refundAmount,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<PaymentReceipt?> FindPaymentByPurchaseAsync(
        PurchaseId purchaseId,
        CancellationToken cancellationToken = default);
}
```

### 3.4 Foreign-to-Domain Translation Mapping Table

The table is the normative port-to-wire mapping. Foreign contract DTO names use the `*_DTO` suffix. UUID text is emitted in canonical `D` format with `CultureInfo.InvariantCulture`; UUID parsing uses `Guid.TryParse` (UUID syntax is culture-independent). Decimal formatting/parsing uses `CultureInfo.InvariantCulture`; localized numeric formatting or parsing is not permitted.

| Exact `IPaymentGatewayPort` method signature | Foreign contract fields and CLR types | Translation/formatting and parsing contract | Domain result | Exact failure mapping (`DomainException.Code`) |
|---|---|---|---|---|
| `Task<PaymentReceipt> CapturePaymentAsync(PurchaseId purchaseId, Money expectedAmount, Guid idempotencyKey, CancellationToken cancellationToken = default)` | Request `GatewayChargeRequest_DTO`: `amount` (`long`), `currency` (`string`), `metadata` (`IReadOnlyDictionary<string,string>`, key `purchase_id` and UUID string value), `idempotency_key` (`string`). Response `GatewayChargeResponse_DTO`: `id` (`string`), `status` (`string`), `amount_received` (`long`), `currency` (`string`), `metadata` (`IReadOnlyDictionary<string,string>`), `processed_at` (`DateTimeOffset`). | Format decimal amounts through `Money.Amount.ToString(CultureInfo.InvariantCulture)` and parse with `decimal.Parse(..., CultureInfo.InvariantCulture)` before scaling. Normalize currency with `Trim().ToUpperInvariant()`; emit lowercase with `ToLowerInvariant()`. The outbound `amount` is `Money.Amount * 10^minorUnits`, rounded to integer with `MidpointRounding.ToEven` and checked into `long`; scales are PLN/EUR/USD/GBP/CHF=2 and JPY=0. Format purchase UUID and idempotency key as `ToString("D", CultureInfo.InvariantCulture)`. | `PaymentReceipt(PaymentId, PurchaseId, Money, DateTimeOffset)` | Provider error fields are translated by `PaymentGatewayTranslator.ToDomainException(...)` as detailed in the business-error rows below. |
| Capture amount: response `amount_received` (`long`) + `currency` (`string`) | Inbound provider minor-unit amount and currency code (e.g. `8000`, `"eur"`). | Normalize currency with `Trim().ToUpperInvariant()`. Decode as `amount_received / 10^minorUnits`; construct `Money.Of(decodedAmount, normalizedCurrency)`. Currency scales and invariant numeric parsing are as specified in the capture row. | `Money` | Unsupported currency or invalid domain amount is rejected by value-object validation; it is not translated into a business provider error code. |
| Capture purchase identity: response `metadata["purchase_id"]` (`string`, UUID) | Inbound `GatewayChargeResponse_DTO.metadata`, key `purchase_id`. | Parse the metadata string with `Guid.TryParse`; wrap the result as `PurchaseId`. The capture request writes this key using the canonical invariant `D` UUID string. | `PurchaseId` in `PaymentReceipt` | Invalid/missing UUID metadata is a translator input validation failure, not one of the listed provider business error codes. |
| Capture gateway reference: response `id` (`string`, opaque provider reference) | Inbound `GatewayChargeResponse_DTO.id`; `status` is `string`, `processed_at` is `DateTimeOffset`. | Require non-empty `id` and `status == "succeeded"` (case-insensitive). Treat `id` as the external payment reference; derive the stable internal `PaymentId` from the first 16 bytes of SHA-256 over UTF-8 `id`. Retain `processed_at`. | External gateway reference mapped to internal `PaymentId` | Invalid/missing response fields are translator input validation failures, not provider business error mappings. |
| `Task<RefundReceipt> IssueRefundAsync(PaymentId paymentId, PurchaseId purchaseId, Money refundAmount, Guid idempotencyKey, CancellationToken cancellationToken = default)` | Request `GatewayRefundRequest_DTO`: `amount` (`long`), `currency` (`string`), `payment_id` (`string`), `idempotency_key` (`string`). Response `GatewayRefundResponse_DTO`: `id` (`string`), `amount` (`long`), `currency` (`string`), `processed_at` (`DateTimeOffset`). | Use the same currency normalization, minor-unit scale, invariant decimal formatting/parsing, and `MidpointRounding.ToEven` rules as capture. Format `payment_id` from `PaymentId.Value` and `idempotency_key` as `ToString("D", CultureInfo.InvariantCulture)`. Map the opaque refund `id` to a deterministic `RefundId` using the first 16 bytes of SHA-256 over UTF-8 `id`; decode `amount / 10^minorUnits` into `Money.Of(...)`; retain `processed_at`. `purchaseId` is in the domain port signature but is not sent in the current foreign refund request. | `RefundReceipt(RefundId, original PaymentId, Money, DateTimeOffset)` | Refund-specific provider business errors are not currently translated by `PaymentGatewayTranslator`; do not infer capture mappings for refund errors. |
| `Task<PaymentReceipt?> FindPaymentByPurchaseAsync(PurchaseId purchaseId, CancellationToken cancellationToken = default)` | Lookup key is foreign `metadata["purchase_id"]` (`string`, UUID); returned charge uses `GatewayChargeResponse_DTO` fields above. | Format purchase UUID as `ToString("D", CultureInfo.InvariantCulture)` for lookup. Parse the response through the same `Money`, `PurchaseId`, and external-reference mappings as capture. Not found returns `null`. | `PaymentReceipt` or `null` | Provider business errors use the capture mappings below; transport failures use the adapter mapping below. |
| Foreign error schema: `GatewayError_DTO` | `code` (`string`), `decline_code` (`string?`), `http_status` (`int?`), `amount_received` (`long?`), `currency` (`string?`). | `PaymentGatewayTranslator.ToDomainException(error, purchaseId, expectedAmount)` dispatches on `code`; `decline_code` and `http_status` do not affect its mapping. If both `amount_received` and `currency` are present, decode the amount using the currency's minor-unit scale. | Provider failure fields supplied to the translator | The exact recognized `code` values and domain `Code` mappings follow. |
| `GatewayError_DTO.code == "amount_received_mismatch"` (`code`: `string`; optional `amount_received`: `long`; optional `currency`: `string`) | Inbound capture business error. | `PaymentGatewayTranslator.ToDomainException(error, purchaseId, expectedAmount)` maps the code. When actual amount and currency are present, decode the minor units; if absent, current translator uses expected amount as the reported actual amount. | Domain failure | `PaymentAmountMismatchException`; `DomainException.Code` = `payment_amount_mismatch`. |
| `GatewayError_DTO.code == "payment_intent_expired"` or `"charge_expired"` (`code`: `string`) | Inbound capture business error. | `PaymentGatewayTranslator.ToDomainException(...)` maps either exact provider code. | Domain failure | `PaymentDeadlineExceededException`; `DomainException.Code` = `payment_deadline_exceeded`. |
| `GatewayError_DTO.code == "card_declined"` or `"insufficient_funds"` (`code`: `string`; optional `decline_code`: `string`) | Inbound capture business error. | `PaymentGatewayTranslator.ToDomainException(...)` maps either exact provider code to the same domain failure. | Domain failure | `PaymentDeclinedByProviderException`; `DomainException.Code` = `payment_declined_by_provider`. |
| Capture/refund adapter transport failure: HTTP `502` / `503` / `504` or socket `TimeoutException` | HTTP response status or transport exception; not a translator DTO mapping. | `PaymentGatewayAdapter` / `*Adapter` handles transient transport failures and throws `PaymentGatewayUnavailableException`; it does not call `PaymentGatewayTranslator` for these. Resilience retries follow [`resilience-policies.md`](./resilience-policies.md). At the HTTP boundary the RFC 9457 error is `503 Service Unavailable` with `errorCode: billing.gateway_unavailable` and the catalog `Retry-After` behavior in [`rest-and-error-catalog.md`](./rest-and-error-catalog.md). | Domain/infrastructure fault | `PaymentGatewayUnavailableException`; `DomainException.Code` = `payment_gateway_unavailable`. The outward HTTP `errorCode` is `billing.gateway_unavailable`. |
| Any other `GatewayError_DTO.code` (`string`) on capture | Inbound provider error code not explicitly recognized above. | `PaymentGatewayTranslator.ToDomainException(...)` uses its fallback mapping. | Domain failure | `PaymentGatewayUnavailableException`; `DomainException.Code` = `payment_gateway_unavailable`. |

**Implementation gaps to resolve when coding the ACL:** `PaymentGatewayAdapter` currently turns unsuccessful HTTP responses into `PaymentGatewayUnavailableException` without deserializing `GatewayError_DTO`; `FindPaymentByPurchaseAsync` has no matching adapter method (the existing lookup takes `PaymentId`); and the refund adapter has no foreign error-code translation. These remain documented gaps, not completed behaviors.
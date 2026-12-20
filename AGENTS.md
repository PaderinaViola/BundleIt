# AGENTS.md — Architectural Constitution for BundleIt (`EShopService`)

This file is the root architectural constitution for AI coding agents and developers working in the `EShopService` (`.NET 10`) repository. Every task must obey the **Spec-Anchored** workflow: consult or update the specifications in `docs/` first, write failing tests (RED), implement the code (GREEN), and verify all fitness functions (`dotnet test`).

The `docs/architecture/*.md` specifications are the Single Source of Truth for domain models, state transitions, context boundaries, architecture, integration, and operational policies. Consult the relevant specification before changing code; update it first when a requirement changes.

---

## 1. Map of Sources of Truth (Read Before Coding)

| Artifact | Path | Authority Over |
|---|---|---|
| **Value Objects & Invariants** | `docs/architecture/aggregates-and-invariants.md` | Ubiquitous Language, Value Objects (`Money`, `Quantity`, `TaxId`, `BillingDetails`, `PaymentDeadline`, `UsageSummary`, `SeriesPart`, `ArtFile`), strongly typed IDs, and Invariants #1–#17. |
| **Purchase State Machine** | `docs/architecture/stateDiagram-purchase.md` | `Purchase` lifecycle states, transitions `T1`–`T9`, `IRefundEligibilityPolicy` Strategy implementations, and Given-When-Then TDD test cases. |
| **Strategic Design & Context Map** | `docs/architecture/context-map.md` | Subdomain classification (`Core`, `Supporting`, `Generic`), `Purchasing` Bounded Context Canvas, Context Map patterns, `Shared Kernel` boundaries, and the Payment Gateway ACL specification. |
| **Architectural Fitness Functions** | `docs/architecture/fitness-functions.md` | Static guards (`FF-01`..`FF-05`), dynamic/contract SLO guards (`FF-06`..`FF-07`), boundary placement diagram, API versioning policy, and `CleanArchitectureGuardTests` predicates. |
| **Decomposition Roadmap** | `docs/architecture/decomposition-roadmap.md` | Disintegrators vs. Integrators, module extraction order (Stages 0–3), Data Surgery (`Database-per-Service`), and the Strangler Fig migration plan for `Billing / Payouts`. |
| **ADR-003 & NFR Scenarios** | `docs/architecture/adr-003-decomposition-and-communication.md` | Cross-context HTTP/event rules, Polly v8 resilience parameter contract, and NFR quality attribute scenarios. |
| **Resilience Policy Calibration** | `docs/architecture/resilience-policies.md` | Any Polly v8 / `Microsoft.Extensions.Http.Resilience` pipeline implementation **MUST** use this specification's calibrated layer order and numeric parameters. |
| **OpenAPI 3.1 API Contracts** | `docs/contracts/openapi-*.yaml` | Contract-First routes, request/response DTO schemas, JSON Schema constraints, required `Idempotency-Key` headers, and RFC 9457 `ProblemDetails` errors. |
| **REST & Error Catalog** | `docs/architecture/rest-and-error-catalog.md` | REST resource/state transitions, cursor pagination, server-side idempotency execution, and RFC 9457 status/error/retry mappings. |
| **Kafka Event Topology** | `docs/architecture/kafka-topology.md` | Asynchronous **Bundle Purchase → Payment → License Issuance** topics, `sealed record` integration events (no `*_DTO` suffix), partition keys, and DLQ/commit rules. |

Any Polly v8 or `Microsoft.Extensions.Http.Resilience` pipeline implementation **MUST** use the calibrated layer order and numeric parameters in `docs/architecture/resilience-policies.md`: `Fallback` -> `TotalRequestTimeout` -> `Retry` -> `Circuit Breaker + Bulkhead` -> `AttemptTimeout`; `AttemptTimeout = 3.0 s`, `MaxRetryAttempts = 3` with exponential `BaseDelay = 1.0 s` and jitter, `TotalRequestTimeout = 22.0 s`, circuit breaker `FailureRatio = 0.60` / `SamplingDuration = 30 s` / `MinimumThroughput = 10` / `BreakDuration = 12 s`, and bulkhead `PermitLimit = 50` / `QueueLimit = 25`.

### Four Clean Architecture layers and CQRS

- **Domain:** Keep `*.Domain` and `BundleIt.SharedKernel` pure: no EF Core packages/references or ORM attributes (including `[Key]`, `[Table]`, and `[Column]`); no public setters. Enforce invariants in domain methods and use immutable value objects and typed IDs.
- **Application:** Depend only on domain/shared-kernel abstractions; keep command/query handlers `internal sealed`. Commands load tracked aggregates for mutation (including required child collections); read queries use `.AsNoTracking()` and map to read models.
- **Infrastructure:** Keep `DbContext`, repositories, mappings, and adapters `internal sealed`. Put external contracts and translators/adapters under `Infrastructure/Acl` and keep those implementation types `internal sealed`; never expose provider DTOs through ports.
- **Presentation:** Keep controllers thin; inject application service interfaces only, delegate business logic, and use centralized exception handling rather than controller `try-catch` blocks.

Domain and translator unit tests use xUnit's **Arrange–Act–Assert (AAA)** structure and real domain/value objects; do not mock domain logic or translators. Mock only external boundaries when an application/infrastructure test requires isolation.

---

## 2. Hierarchy Rule ("Closest Wins") & Module Microarchitectures

When a subdirectory contains its own `AGENTS.md` (e.g., `src/Services/Purchasing/AGENTS.md`), its specific rules specialize this root constitution:

- **`Purchasing` & `Bundles` (Core Subdomains):** **Rich Domain Model + Hexagonal / Clean Architecture + CQRS.** All business invariants live inside Aggregate Roots (`Purchase`, `Cart`, `Bundle`) and immutable `sealed record` Value Objects. Controllers and Application Handlers must never contain domain validation logic.
- **`ContentLibrary` (Supporting Subdomain):** **Event Sourcing + CQRS.** `UsageRecord` captures opens/downloads as an immutable event stream; read models (`UsageSummary`, `Subscriber's library`) use `.AsNoTracking()` SQL projections.
- **`Licensing` (Supporting Subdomain):** **Rich Domain Model + Hexagonal Architecture.** Coordinates watermark injection and copyright `Report` takedowns with `ContentLibrary`.
- **`Billing` (Generic Subdomain):** **Transaction Script / Active Record + Anti-Corruption Layer (ACL).** External payment and payout provider SDKs/DTOs are strictly encapsulated behind `IPaymentGatewayPort` and `internal` translators/adapters in `EShopService.Billing.Infrastructure.Acl`.

---

## 3. Architectural Prohibitions & Fitness Functions (`FF-01`..`FF-07`)

Full technical predicates live in `docs/architecture/fitness-functions.md`. All pull requests and agent sessions must pass `CleanArchitectureGuardTests` (`dotnet test`):

1. **`FF-01` (Domain Purity):** `EShopService.*.Domain` and `BundleIt.SharedKernel` must have **0** dependencies on `*.Application`, `*.Infrastructure`, `*.Presentation`, `Microsoft.EntityFrameworkCore`, `Microsoft.AspNetCore.*`, `System.Text.Json`, or `Npgsql`, and **0** ORM/JSON attributes (`[Table]`, `[Key]`, `[Column]`, `[ForeignKey]`, `[JsonPropertyName]`).
2. **`FF-02` (Rich Domain Encapsulation):** Aggregate Roots and Entities in `EShopService.*.Domain` (`Purchase`, `Cart`, `CartLine`, `Bundle`, `BundleItem`, `AccessRight`, `UsageRecord`, `Payout`) must expose **0** `public set;` properties and **0** public parameterless constructors. State changes occur only via Ubiquitous Language methods and static Factory Methods.
3. **`FF-03` (Application & CQRS Encapsulation):** `EShopService.*.Application` must have **0** dependencies on `*.Infrastructure` or `*.Presentation`, and all `*CommandHandler` and `*QueryHandler` classes must be `internal sealed`.
4. **`FF-04` (ACL Boundary Containment):** External gateway models (`GatewayChargeRequestDto`, `GatewayChargeResponseDto`, `GatewayErrorResponseDto`), `PaymentGatewayTranslator`, `StripePaymentHttpAdapter`, and `PaymentGatewayAclFacade` inside `EShopService.Billing.Infrastructure.Acl` must be `internal` (`!IsPublic`) and never appear in `IPaymentGatewayPort` signatures.
5. **`FF-05` (Service & Schema Isolation — Database-per-Service):** Bounded Context projects (`EShopService.<ContextA>.*`) must have **0** `<ProjectReference>` or namespace dependencies on another Bounded Context (`EShopService.<ContextB>.*`), except `BundleIt.SharedKernel`. Database migrations must contain **0** cross-schema `FOREIGN KEY` constraints.
6. **`FF-06` & `FF-07` (Contract & Runtime SLOs):** 100% of HTTP responses must conform to `docs/contracts/openapi-billing.yaml` (`application/problem+json` with `errorCode`), meet $p_{95} < 400\text{ ms}$ latency and $< 0.1\%$ `5xx` error budgets, and produce **0** duplicate operations on repeated `Idempotency-Key` calls.

---

## 4. API & Integration Standards

- **Contract-First OpenAPI 3.1:** Implement HTTP controllers and typed `IHttpClientFactory` consumers strictly against the applicable `docs/contracts/openapi-*.yaml` contract. Do not share `.dll` contract assemblies across services; use minimal **Tolerant Reader** DTOs on the consumer side.
- **Versioning & Backward Compatibility:** Follow `/api/v1/` URI versioning, Postel's Law (`additionalProperties: false` on requests, liberal reading on responses), and RFC 8594 `Deprecation` / `Sunset` headers as specified in `docs/architecture/fitness-functions.md`.
- **Business Intent Endpoints:** Model state transitions as intent sub-resources (`POST /api/v1/payments/authorizations`, `POST /api/v1/payments/{paymentId}/refunds`, `POST /api/v1/payouts/disbursements`), never anemic `PUT` state overwrites.
- **REST resource and transition design:** Use versioned `/api/v1/` resource paths and noun-based intention sub-resources for state changes. Never use an anemic `PUT` to overwrite a whole aggregate; `PUT` may replace a specific sub-resource only. Keep routes, status codes, and lifecycle preconditions aligned with `docs/architecture/rest-and-error-catalog.md` and the relevant OpenAPI contract.
- **Mandatory Idempotency & RFC 9457 Problem Details:** Every mutating `POST` endpoint must require the `Idempotency-Key` UUID header. Derive or obtain it deterministically from the business intent before entering Polly retries and reuse it with an identical payload; never call `Guid.NewGuid()` inside a Polly Retry delegate or retried HTTP method. Document `Idempotent-Replayed` on replayable success responses. Return errors as RFC 9457 `application/problem+json` using the catalog's `errorCode`, HTTP status, and retry semantics. Controllers must contain zero `try-catch` blocks: the central ASP.NET Core `IExceptionHandler` maps validation, domain, idempotency, and infrastructure failures and preserves the W3C `traceId`.
- **Stable keys across Polly retries:** Derive or obtain `Idempotency-Key` deterministically from the business intent (for example, `{purchaseId}:{attemptNumber}` encoded as a UUID, or passed on the command) and persist it before entering Polly's retry loop. Reuse the same key and payload on every retry; never call `Guid.NewGuid()` inside a retried HTTP method. A new business attempt receives a new attempt number/key.
- **Lab 6 Contract-First alignment:** Maintain 100% alignment with the applicable `docs/contracts/openapi-*.yaml` contract: routes use `/api/v1/...`; JSON property names, required fields, nullable C# types, and every JSON Schema constraint must match. Apply DataAnnotations such as `[Required]`, `[Range]`, `[RegularExpression]`, `[StringLength]`, `[MinLength]`, and `[MaxLength]` where applicable. Serialize string enums with `JsonStringEnumConverter` using the contract's exact enum values. Mutating requests must require `Idempotency-Key`; verify its associated payload by a SHA-256 digest and return RFC 9457 `application/problem+json` errors with a stable `errorCode` for mismatches and other errors.
- **Integration tests:** Inside `*.IntegrationTests`, never use `UseInMemoryDatabase` or repository/handler mocks (for example, `Mock<IRepository>`). Testcontainers with real SQL Server and Redis containers are mandatory.
- **Kafka Event-Driven Integration (`docs/architecture/kafka-topology.md`):**
  1. **Message Key = Partition Key:** Set `Key = integrationEvent.PartitionKey` (`PurchaseId`, or `BundleId` for compacted snapshots) — never `null` or `EventId` — with `Acks = Acks.All` and `EnableIdempotence = true`.
  2. **Manual Commit After Persistence:** Configure consumers with `EnableAutoCommit = false`, `EnableAutoOffsetStore = false`, and `PartitionAssignmentStrategy.CooperativeSticky`; call `_consumer.Commit(result)` only after `SaveChangesAsync()` succeeds (deduplicating on `eventId`).
  3. **Fresh DI Scope per Message:** Open `await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();` per consumed message in `BackgroundService` loops; keep Infrastructure Kafka producers/consumers `internal sealed` and event records free of `*_DTO` suffixes.
  4. **DLQ for Non-Retriable Schema/JSON Errors:** Route `JsonException` / invalid-schema poison pills (0 retries) with `x-*` headers to `<topic>.dlq` (`acks = all`) before committing the main offset; never send business rejections (`PaymentFailed`, `LicenseIssuanceFailed`) to `.dlq`.
- **Repo-root CLI commands:** Every CLI command run from the repository root must specify `EShopService.sln` or a single `.csproj` path.

---

## 5. Known Spec-to-Code Backlog Items

- **`SeriesId` & `SeriesPart` in `EShopService.Bundles.Domain`:** Defined in `docs/architecture/aggregates-and-invariants.md` (Sections 3 & 4) but not yet added to `EShopService.Bundles.Domain/ValueObjects/Identifiers.cs` or `Bundle.cs`. When working on the `Bundles` context, implement `SeriesId` (`readonly record struct`), `SeriesPart` (`sealed record`), and the corresponding EF Core configuration + migration.

---

## 6. Closed Verification Loop & Command

Follow **Plan -> Red -> Green** for every change, then refactor and perform the mutation sanity check:
1. Write xUnit tests from the Given-When-Then tables in `docs/architecture/stateDiagram-purchase.md` **before** writing production code.
2. Run the full test and architecture guard suite from the repository root, specifying the solution or a single project path:
   ```bash
   dotnet build EShopService.sln --no-restore
   dotnet test EShopService.sln --no-build
   dotnet test EShopService.sln --filter "FullyQualifiedName~CleanArchitectureGuardTests"
   ```
3. Perform a quick mutation sanity check (temporarily comment out a domain guard or invariant check to confirm the test suite turns RED, then restore it).
4. Write domain and translator tests with xUnit AAA (Arrange–Act–Assert), without mocks for domain or translator logic.

---

## 7. Summary of Architectural Guards (Fitness Functions FF-01 through FF-07)

| ID | Layer / Scope | Rule | Verifiable via |
|---|---|---|---|
| **FF-01** | `*.Domain` | **0** NuGet deps on `*.Application`, `*.Infrastructure`, `*.Presentation`, `Microsoft.EntityFrameworkCore.*`, `Microsoft.AspNetCore.*`, `System.Text.Json`, `Npgsql` + **0** ORM/JSON attributes (`[Table]`, `[Key]`, `[Column]`, `[JsonPropertyName]`, etc.) | `CleanArchitectureGuardTests.FF01` + manual code review |
| **FF-02** | `*.Domain` aggregates & entities | **0** `public set;` properties, **0** public parameterless constructors. State changes only via Ubiquitous Language methods & factory methods. | `CleanArchitectureGuardTests.FF02` + xUnit integration tests |
| **FF-03** | `*.Application` | **0** references to `*.Infrastructure` or `*.Presentation`. All `*CommandHandler` and `*QueryHandler` classes must be `internal sealed`. | `CleanArchitectureGuardTests.FF03` + build verification |
| **FF-04** | `*.Infrastructure.Acl` | External DTOs and translators must be `internal` (`!IsPublic`). Never leak ACL types into `IPort` signatures. | `CleanArchitectureGuardTests.FF04` + code review |
| **FF-05** | Cross-context | **0** `<ProjectReference>` dependencies between `EShopService.<ContextA>.*` and `EShopService.<ContextB>.*` (except `BundleIt.SharedKernel`). Database migrations contain **0** cross-schema `FOREIGN KEY` constraints. | Manual schema + `.csproj` audit |
| **FF-06** | HTTP responses | **100%** conform to `docs/contracts/openapi-billing.yaml`. All errors are `application/problem+json` with `errorCode` (RFC 9457). | Consumer-Driven Contract tests + schema validators |
| **FF-07** | Runtime SLOs | $p_{95} < 400\text{ ms}$ latency, $< 0.1\%$ error rate. Idempotent operations with `Idempotency-Key` guarantee **0** duplicates. | Load tests + Chaos Engineering (Polly) tests |
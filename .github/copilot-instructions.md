# GitHub Copilot Instructions for BundleIt (`EShopService`)

This document is the **GitHub Copilot-compatible** subset of [`AGENTS.md`](../AGENTS.md) in the root of the repository. Use these rules when working with AI code generation in this project.

The `docs/architecture/*.md` specifications are the Single Source of Truth for domain models, state transitions, context boundaries, architecture, integration, and operational policies. Consult the relevant specification before changing code; update it first when a requirement changes.

---

## 1. Architecture & Layering Rules

### 1.0 Sources of Truth

| Artifact | Authority | Path |
|---|---|---|
| Domain values and invariants | Value Objects, typed IDs, invariants #1–#17 | `docs/architecture/aggregates-and-invariants.md` |
| Purchase state machine | Lifecycle transitions T1–T9 and refund rules | `docs/architecture/stateDiagram-purchase.md` |
| Bounded contexts and ACL | Context boundaries and integration patterns | `docs/architecture/context-map.md` |
| REST and error catalog | Resource/state design, idempotency execution, RFC 9457 mapping | `docs/architecture/rest-and-error-catalog.md` |
| Resilience policy calibration | Any Polly v8 / `Microsoft.Extensions.Http.Resilience` pipeline implementation **MUST** use this specification's calibrated layer order and numeric parameters. | `docs/architecture/resilience-policies.md` |
| Architectural fitness functions | Static and runtime guard predicates, API versioning, and quality thresholds | `docs/architecture/fitness-functions.md` |
| Decomposition roadmap | Context extraction sequence, database-per-service, and Strangler Fig plan | `docs/architecture/decomposition-roadmap.md` |
| ADR-003 and NFR scenarios | Cross-context communication and resilience requirements | `docs/architecture/adr-003-decomposition-and-communication.md` |
| Kafka event topology | Async Kafka topics, `sealed record` integration events (no `*_DTO` suffix), partition keys, and producer/consumer rules | `docs/architecture/kafka-topology.md` |
| OpenAPI API contracts | Contract-First routes, request/response DTO schemas, JSON Schema constraints, idempotency, and RFC 9457 errors | `docs/contracts/openapi-*.yaml` |

### 1.1 Domain Layer (`*.Domain`) — Absolute Purity

**Domain assemblies (`EShopService.*.Domain` and `BundleIt.SharedKernel`) must have:**

- ? **0 NuGet package dependencies** beyond `System.*` (BCL only)
- ? **0 EF Core references** (`Microsoft.EntityFrameworkCore.*`)
- ? **0 ASP.NET references** (`Microsoft.AspNetCore.*`)
- ? **0 JSON/XML serialization attributes** (`[JsonPropertyName]`, `[XmlElement]`)
- ? **0 ORM attributes** (`[Table]`, `[Key]`, `[Column]`, `[ForeignKey]`)
- ? **0 public settable properties** (`public set;`). Use `private set;` only
- ? **0 public parameterless constructors**. Provide private constructors for EF Core materialization only
- ? All state changes via Ubiquitous Language methods (e.g., `bundle.Publish()`, `purchase.ConfirmPayment()`)
- ? Static factory methods for aggregate creation (e.g., `BundleId.New()`)

**Allowed in Domain:**
- Sealed records (`sealed record Money { ... }`)
- Enums (`enum LicenseType { Personal, Commercial }`)
- Private fields with computed properties (`private BundleStatus _status; public bool IsArchived => _status == BundleStatus.Archived;`)
- Domain exceptions (`public sealed class BundleArchivedException : DomainException { ... }`)

### 1.2 Application Layer (`*.Application`) — CQRS + Encapsulation

**Application assemblies must:**

- ? Have **0 dependencies on `*.Infrastructure` or `*.Presentation`** (only on `*.Domain` and `BundleIt.SharedKernel`)
- ? Treat `*.Domain` repositories as **interfaces only** (e.g., `IBundleRepository`, not concrete `SqlBundleRepository`)
- ? Have all **Command Handlers and Query Handlers marked `internal sealed`**
- ? Use **`.AsNoTracking()`** on read-only list queries (`GetAllAsync`)
- ? **NOT use `.AsNoTracking()`** on queries that load aggregates for modification (`GetByIdAsync` for mutations)
- ? Ensure child collections/navigation properties are eagerly loaded (`.Include(x => x.Items)`)

**Command vs. Query Pattern:**
```csharp
// ? WRONG: public handler, missing mutation checks
public class PublishBundleCommandHandler { }

// ? CORRECT: internal sealed, tracks for mutations
internal sealed class PublishBundleCommandHandler 
{
    public async Task Handle(PublishBundleCommand cmd)
    {
        var bundle = await repo.GetByIdAsync(cmd.BundleId); // Tracked
        bundle.Publish();
        await repo.SaveAsync(bundle);
    }
}

// ? WRONG: handler uses tracking on read-only query
internal sealed class GetAllBundlesQueryHandler
{
    public async Task<List<BundleDto>> Handle()
    {
        var bundles = await repo.GetAllAsync(); // Uses .AsNoTracking()
    }
}
```

### 1.3 Infrastructure Layer (`*.Infrastructure`) — ACL + Persistence

**Infrastructure assemblies must:**

- ? Have `DbContext` marked **`internal sealed`**
- ? Have all repository implementations marked **`internal sealed`**
- ? Have all ACL translators and gateway adapters marked **`internal sealed`** (never `public`)
- ? Isolate external gateway DTOs in **`Infrastructure/Acl/ExternalContracts/`** as `internal sealed` classes
- ? Use **Migration history table scoped to schema**: `sqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "bundles")`
- ? Support **dual provider persistence**: InMemory (dev/test) via `options.UseInMemoryDatabase()` and SQL Server via `options.UseSqlServer()`

**ACL Pattern (Anti-Corruption Layer):**
```csharp
// ? WRONG: External DTO leaked into IPort
public interface IPaymentGatewayPort
{
    Task<StripePaymentResponseDto> CaptureAsync(StripeChargeRequestDto req);
}

// ? CORRECT: Domain types in port, ACL hidden in Infrastructure
public interface IPaymentGatewayPort
{
    Task<PaymentReceipt> CapturePaymentAsync(Money amount, Guid idempotencyKey);
}

// In Infrastructure/Acl:
internal sealed class StripePaymentAdapter : IPaymentGatewayPort
{
    private readonly HttpClient _client;

    public async Task<PaymentReceipt> CapturePaymentAsync(Money amount, Guid idempotencyKey)
    {
        var request = new StripeChargeRequestDto { amount_cents = /* translate */ };
        var response = await _client.PostAsJsonAsync(/* ... */);
        return TranslateResponse(response); // ? Translation happens here
    }
}

// Never allow external types to leak:
internal sealed class PaymentGatewayTranslator
{
    // ? Maps Money (domain) to Stripe's (amount_cents, currency)
    public StripeChargeRequestDto TranslateToStripe(Money amount) { ... }

    // ? Maps Stripe error code to domain exception
    public DomainException TranslateError(StripeErrorDto err) { ... }
}
```

### 1.4 Presentation Layer (`*.Presentation`) — Thin Controllers

**Controllers must:**

- ? Inject only the **`IServiceInterface`**, never repositories or `DbContext`
- ? Delegate all business logic to `*.Application` services
- ? Contain **zero `try-catch` blocks**; let the central ASP.NET Core `IExceptionHandler` map validation, domain, idempotency, and infrastructure failures
- ? Return RFC 9457 `application/problem+json` errors with stable `errorCode` and preserved W3C `traceId`
- ? Return structured responses aligned to `docs/contracts/openapi-*.yaml` and `docs/architecture/rest-and-error-catalog.md`

### 1.4.1 Domain and translator testing

Use xUnit tests in **Arrange–Act–Assert (AAA)** form. Test domain invariants and translator mappings with real domain/value objects, without mocks for domain or translator logic. Mock only external boundaries when an application/infrastructure test requires isolation.

### 1.5 REST, Idempotency & Error Handling

- Use versioned `/api/v1/` paths and noun-based intention sub-resources for state changes; never use an anemic `PUT` to replace a whole aggregate.
- Require a UUID `Idempotency-Key` on every mutating `POST`. Derive or obtain it from the business intent before entering Polly retries, reuse the same key and payload across retries, and never call `Guid.NewGuid()` inside a Polly Retry delegate or retried HTTP method.
- Document `Idempotent-Replayed` on replayable `200`/`201` responses. A concurrent in-flight request returns `409` with `Retry-After`; a payload mismatch returns `422`; transient provider outages return `503` and may be retried only with the identical key and payload.
- Map all exceptions centrally through `IExceptionHandler` to `application/problem+json`; controllers must not catch errors or construct ad-hoc problem responses. Follow the REST/error catalog and OpenAPI contract.
- **Lab 6 Contract-First alignment:** Maintain 100% alignment with the applicable `docs/contracts/openapi-*.yaml` contract: routes use `/api/v1/...`; JSON property names, required fields, nullable C# types, and every JSON Schema constraint must match. Apply DataAnnotations such as `[Required]`, `[Range]`, `[RegularExpression]`, `[StringLength]`, `[MinLength]`, and `[MaxLength]` where applicable. Serialize string enums with `JsonStringEnumConverter` using the contract's exact enum values. Mutating requests must require `Idempotency-Key`; verify its associated payload by a SHA-256 digest and return RFC 9457 `application/problem+json` errors with a stable `errorCode` for mismatches and other errors.
- **Integration tests:** Inside `*.IntegrationTests`, never use `UseInMemoryDatabase` or repository/handler mocks (for example, `Mock<IRepository>`). Testcontainers with real SQL Server and Redis containers are mandatory.
- **Kafka Event-Driven Integration (`docs/architecture/kafka-topology.md`):**
  1. **Message Key = Partition Key:** Set `Key = integrationEvent.PartitionKey` (`PurchaseId`, or `BundleId` for compacted snapshots) with `Acks = Acks.All` and `EnableIdempotence = true`.
  2. **Manual Commit After Persistence:** Use `EnableAutoCommit = false`, `EnableAutoOffsetStore = false`, and `PartitionAssignmentStrategy.CooperativeSticky`; call `_consumer.Commit(result)` only after `SaveChangesAsync()` succeeds (deduplicating on `eventId`).
  3. **Fresh DI Scope per Message:** Create `await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();` per message in `BackgroundService` loops; keep Infrastructure Kafka producers/consumers `internal sealed` and integration events free of `*_DTO` suffixes.
  4. **DLQ for Non-Retriable Errors:** Route `JsonException`/schema poison pills (0 retries) with `x-*` headers to `<topic>.dlq` (`acks = all`) before committing; never route business rejections (`PaymentFailed`, `LicenseIssuanceFailed`) to `.dlq`.
- **Repo-root CLI commands:** Every CLI command run from the repository root must specify `EShopService.sln` or a single `.csproj` path.

---

## 2. Database Persistence Patterns

### 2.1 EF Core Configuration (`IEntityTypeConfiguration<T>`)

**All entity mappings must be `internal sealed` and in `Persistence/Configurations/`:**

```csharp
internal sealed class BundleConfiguration : IEntityTypeConfiguration<Bundle>
{
    public void Configure(EntityTypeBuilder<Bundle> builder)
    {
        // ? Schema-scoped table
        builder.ToTable("Bundles", schema: "bundles");

        // ? Strongly typed ID with no auto-generation (C# creates Guid)
        builder.Property(b => b.Id)
            .HasConversion(id => id.Value, value => new BundleId(value))
            .ValueGeneratedNever();

        // ? Value Object flattened to multiple columns
        builder.OwnsOne(b => b.PersonalPrice, money =>
        {
            money.Property(m => m.Amount).HasColumnName("PersonalPriceAmount").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("PersonalPriceCurrency").HasMaxLength(3);
        });

        // ? Owned collection mapped to separate table
        builder.OwnsMany(b => b.Items, item =>
        {
            item.ToTable("BundleItems", schema: "bundles");
            item.WithOwner().HasForeignKey("BundleId");
            item.HasKey("BundleId", nameof(BundleItem.ItemId));
        });

        // ? Backing field navigation with property access mode
        builder.Navigation(b => b.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // ? Computed properties ignored
        builder.Ignore(b => b.IsArchived);
    }
}
```

### 2.2 Repository Pattern

**All repositories must implement the domain interface from `*.Application`:**

```csharp
// *.Application (port)
public interface IBundleRepository
{
    Task<Bundle?> GetByIdAsync(BundleId id, CancellationToken ct = default);
    Task<IReadOnlyList<Bundle>> GetAllAsync(CancellationToken ct = default);
    Task SaveAsync(Bundle bundle, CancellationToken ct = default);
    Task DeleteAsync(Bundle bundle, CancellationToken ct = default);
}

// *.Infrastructure (adapter)
internal sealed class SqlBundleRepository : IBundleRepository
{
    private readonly BundlesDbContext _db;

    public async Task<Bundle?> GetByIdAsync(BundleId id, CancellationToken ct = default)
    {
        // ? Tracked query for mutations + includes child collections
        return await _db.Bundles
            .Include(b => b.Items)
            .FirstOrDefaultAsync(b => b.Id == id, ct);
    }

    public async Task<IReadOnlyList<Bundle>> GetAllAsync(CancellationToken ct = default)
    {
        // ? Read-only queries use AsNoTracking()
        return await _db.Bundles
            .AsNoTracking()
            .Include(b => b.Items)
            .ToListAsync(ct);
    }

    public async Task SaveAsync(Bundle bundle, CancellationToken ct = default)
    {
        // ? Check if entity is Detached before adding
        if (_db.Entry(bundle).State == EntityState.Detached)
            await _db.Bundles.AddAsync(bundle, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Bundle bundle, CancellationToken ct = default)
    {
        _db.Bundles.Remove(bundle);
        await _db.SaveChangesAsync(ct);
    }
}
```

---

## 3. Domain Modeling Rules (from Lab 2 & stateDiagram-purchase.md)

### 3.1 Aggregate Roots

**Aggregates are the guardians of invariants. They must:**

- ? Enforce all business rules in public methods (e.g., `bundle.AddItem()` checks archival status)
- ? Raise domain events (e.g., `PurchasePaid`, `RefundApproved`)
- ? Have private parameterless constructors for EF Core only
- ? Have domain-validated public constructors and factory methods
- ? Never expose navigation properties for mutation (use `.AsReadOnly()`)

### 3.2 Value Objects

**All Value Objects are `sealed record` with self-validating factory methods:**

| Value Object | Replaces | Self-Validation | Example |
|---|---|---|---|
| **`Money`** | `decimal` prices | Validates `Amount >= 0`, `Currency` in catalog, rounds to currency minor units | `Money.Of(60m, "EUR")` |
| **`Quantity`** | `int` counts | Validates `1 <= Value <= 25`, rejects overflow sums | `Quantity.Of(5)` |
| **`TaxId`** | `string` tax IDs | Country code + number format/checksum validation | `TaxId.Parse("PL", "12345678901")` |
| **`PaymentDeadline`** | Date pairs | Validates 15 min–24 h duration, both UTC | `PaymentDeadline.Create(startsAt, expiresAt)` |
| **`UsageSummary`** | `int` counts | Validates counts `>= 0`, provides `WasOpened`/`WasDownloaded` queries | `usage.RecordView()` |

### 3.3 Strongly Typed Identifiers

**All IDs are `readonly record struct` with no setters:**

```csharp
// ? CORRECT
public readonly record struct BundleId(Guid Value)
{
    public static BundleId New() => new(Guid.NewGuid());
}

// ? WRONG: public property with setter
public readonly record struct BundleId(Guid Value)
{
    public Guid Value { get; set; } // Never allow setter
}
```

---

## 4. Exception Handling (Domain ? HTTP)

### 4.1 Domain Exceptions

**All domain exceptions inherit from `DomainException` and have a `snake_case` `Code`:**

```csharp
// ? CORRECT
public sealed class BundleArchivedException : DomainException
{
    public BundleArchivedException(Guid bundleId)
        : base(
            code: "bundle_archived",
            message: $"Bundle '{bundleId}' is archived and cannot accept new items.")
    {
    }
}

// ? WRONG: Missing code or non-snake_case
public sealed class BundleArchivedException : DomainException
{
    public BundleArchivedException(Guid bundleId) 
        : base(message: $"Bundle is archived") { }
}
```

### 4.2 HTTP Mapping (Global Exception Handler)

| Domain Exception | HTTP Status | RFC 9457 `problem+json` |
|---|---|---|
| `PaymentAmountMismatchException` | `422 Unprocessable Entity` | `{ "errorCode": "payment_amount_mismatch", ... }` |
| `PaymentDeadlineExceededException` | `422 Unprocessable Entity` | `{ "errorCode": "payment_deadline_exceeded", ... }` |
| `BundleArchivedException` | `422 Unprocessable Entity` | `{ "errorCode": "bundle_archived", ... }` |
| `EmptyBundleException` | `422 Unprocessable Entity` | `{ "errorCode": "empty_bundle", ... }` |
| `KeyNotFoundException` | `404 Not Found` | `{ "type": "about:blank", "status": 404, ... }` |
| Any unhandled exception | `500 Internal Server Error` | `{ "type": "about:blank", "status": 500, ... }` |

---

## 5. Verification Commands

Follow **Plan -> Red -> Green**: plan against the specifications, write a failing AAA xUnit test, implement the smallest change that passes, then refactor and verify.

Run these commands from the repository root before submitting a pull request, specifying the solution or a single project path:

```bash
# 1. Build without restore (all packages cached)
dotnet build EShopService.sln --no-restore

# 2. Run all tests
dotnet test EShopService.sln --no-build

# 3. Run only architecture guard tests
dotnet test EShopService.sln --filter "FullyQualifiedName~CleanArchitectureGuardTests"
```

**Expected output:**
```
Test summary: total: X; failed: 0; succeeded: X; skipped: 0
```

If any tests fail, do **not** proceed with deployment.

---

## 6. Sources of Truth (External References)

Always consult these before coding:

| Document | Authority Over | Path |
|---|---|---|
| Ubiquitous Language & Value Objects | Glossary, Lab 2 domain models | `docs/architecture/aggregates-and-invariants.md` |
| Purchase State Machine & Invariants | Transitions T1–T9, business rules | `docs/architecture/stateDiagram-purchase.md` |
| Bounded Contexts & ACL Specification | Context Map, Anti-Corruption Layer | `docs/architecture/context-map.md` |
| REST Resource & Error Catalog | REST transitions, idempotency, RFC 9457 mappings | `docs/architecture/rest-and-error-catalog.md` |
| Architectural Fitness Functions | FF-01 through FF-07 technical predicates | `docs/architecture/fitness-functions.md` |
| Kafka Event Topology | Topics, `sealed record` contracts, partition keys, DLQ & commit rules | `docs/architecture/kafka-topology.md` |
| HTTP API Contracts | OpenAPI 3.1 routes, DTO schemas, constraints, and response format | `docs/contracts/openapi-*.yaml` |

---

## 7. Quick Checklist for Code Review

Before merging code, verify:

- [ ] No `public set;` on domain properties
- [ ] No public parameterless constructors in aggregates/entities
- [ ] All domain exceptions have `snake_case` `Code`
- [ ] Repository queries use `.AsNoTracking()` only for read-only operations
- [ ] ACL/external gateway classes are `internal`, not `public`
- [ ] All `*CommandHandler` and `*QueryHandler` are `internal sealed`
- [ ] `DbContext` is `internal sealed`
- [ ] No cross-context project references (except `BundleIt.SharedKernel`)
- [ ] All tests pass: `dotnet test --no-build`
- [ ] Architecture guards pass: `dotnet test --filter "FullyQualifiedName~CleanArchitectureGuardTests"`

# AGENTS.md

## 1. Project Overview & Spec-Anchored Workflow
`UniTask` is a modular monolith built with .NET 10 and Domain-Driven Design (DDD), organized into Bounded Contexts (`Domain`, `Application`, `Infrastructure`, and `Presentation`).

- **Spec-Anchored Development:** Every business or contract change starts by updating the source-of-truth specifications in Git, followed by tests, then code.
- **Hierarchy Rule (Closest Wins):** A local `src/Services/<Context>/AGENTS.md` specializes or overrides rules in this root file for that context.
- **Source-of-Truth Documents (Always consult before coding):**
  - `docs/architecture/aggregates-and-invariants.md` — Aggregates, Value Objects, Ubiquitous Language, and invariants.
  - `docs/architecture/context-map.md` — Subdomain types (Core / Supporting / Generic), Context Map, and ACL boundaries.
  - `docs/architecture/shared-kernel.md` — allowed shared value objects and dependency boundary.
  - `docs/architecture/stateDiagram-applicationLifecycle.md` — Valid lifecycle states and transitions.
  - `docs/architecture/resilience-policies.md` — Polly v8 timeouts, retry budgets, circuit breaker, and bulkhead limits per integration.
  - `docs/architecture/adr/` — Architectural Decision Records.
  - `docs/contracts/openapi-*.yaml` — Contract-First OpenAPI 3.1 specifications.

## 2. Repository Structure
```text
├── docs/
│   ├── architecture/
│   │   ├── adr/
│   │   ├── aggregates-and-invariants.md
│   │   ├── context-map.md
│   │   ├── resilience-policies.md
│   │   └── stateDiagram-applicationLifecycle.md
│   └── contracts/
│       └── openapi-*.yaml
├── src/
│   ├── SharedKernel/
│   │   └── UniTask.SharedKernel/
│   └── Services/
│       ├── ApplicationFulfillment/   # Bounded Context 1
│       ├── TaskManagement/           # Bounded Context 2
│       └── UserIdentity/             # Bounded Context 3
├── tests/
│   ├── Architecture/
│   │   └── UniTask.Architecture.Tests/
│   ├── SharedKernel/
│   │   └── UniTask.SharedKernel.Tests/
│   ├── ApplicationFulfillment/       # Mirrors src/Services/ApplicationFulfillment
│   ├── TaskManagement/               # Mirrors src/Services/TaskManagement
│   └── UserIdentity/                 # Mirrors src/Services/UserIdentity
├── .gitignore
└── AGENTS.md
```

## 3. Build, Test, and Run Commands
Run these commands to verify changes before finishing any task:
- **Restore & Build:** `dotnet build UniTask.slnx --configuration Release`
- **Run Tests:** `dotnet test UniTask.slnx --configuration Release --no-build`
- **Architecture Guards:** `dotnet test UniTask.slnx --configuration Release --no-build --filter "FullyQualifiedName~CleanArchitectureGuardTests"`
- **Format Code:** `dotnet format UniTask.slnx --verify-no-changes`
- **EF Core Migrations:** Not yet configured. Once `.Infrastructure` persistence is added, run `dotnet ef migrations add <Name> --project src/Services/<Context>/UniTask.<Context>.Infrastructure --startup-project src/Services/<Context>/UniTask.<Context>.Presentation --output-dir Persistence/Migrations` (with `UseInMemoryDatabase: false` and `Microsoft.EntityFrameworkCore.Design` in `.Presentation`). Never manually edit `*ModelSnapshot.cs` or committed migrations—create a new migration instead (or `dotnet ef migrations remove` for uncommitted local mistakes).

A task is complete ONLY when `dotnet test` reports `Failed: 0`. Never remove or weaken existing failing tests to make a build pass.

## 4. Architecture & Domain Boundaries
- **No Cross-Context References:** Modules MUST NOT reference another module's `Domain`, `Application`, or `Infrastructure` projects. The only shared code reference allowed is the immutable `UniTask.SharedKernel` project described in `docs/architecture/context-map.md`. Otherwise communicate via public contracts (`Open Host Service` + `Published Language` / `OpenAPI 3.1`) or domain events.
- **Database Isolation (`FF-05`):** Each Bounded Context owns its database schema, `DbContext`, and `__EFMigrationsHistory` table. Cross-schema `FOREIGN KEY` constraints, SQL `JOIN`s, and direct `SELECT`/`UPDATE` on foreign tables are strictly prohibited. Reference external aggregates solely by strongly-typed ID and store immutable data snapshots where needed.
- **Module Microarchitecture:**
  - **Core Subdomains:** Rich Domain Model (Aggregates, Value Objects, Domain Events) + Clean/Hexagonal Architecture + CQRS.
  - **Supporting / Generic Subdomains:** Keep simple (Transaction Script / Active Record / Vertical Slice); do not overengineer with unnecessary aggregates.
- **Shared Kernel:** Only small, immutable, ultra-stable Value Objects (e.g., `Money`, `Currency`) belong in `SharedKernel`. Never add entities, aggregates, shared contract DTOs, or external packages there.
- **Current Shared Kernel project:** `src/SharedKernel/UniTask.SharedKernel/`. Keep its public types limited to the approved value objects in `docs/architecture/context-map.md`.

## 5. Layer Structure & Coding Conventions (.NET 10 / C#)
- **General C#:** Target `.NET 10` with `<Nullable>enable</Nullable>`, `file-scoped namespaces`, primary constructors where appropriate, and `sealed` by default for classes and records. Never invent names for domain classes, exceptions, or Value Objects already defined in `docs/`.
- **Clean Architecture & CQRS Layers per Bounded Context:**
  - `<System>.<Context>.Domain` — Pure business core. ZERO external NuGet packages (no EF Core, JSON, etc.) and references only its own domain types plus the approved Shared Kernel.
  - `<System>.<Context>.Application` — CQRS Commands/Queries (`Features/`), repository interfaces (`I*Repository`), and outbound port interfaces (`Ports/I*Port`). Depends exclusively on `.Domain`.
  - `<System>.<Context>.Infrastructure` — `DbContext`, `IEntityTypeConfiguration<T>`, `Sql*Repository`, `*DataSeeder`, typed `IHttpClientFactory` + Polly v8 pipelines, and `Acl/`. Mark handwritten implementation classes (except `DependencyInjection`) `internal sealed`; EF-generated migrations and model snapshots follow EF tooling visibility requirements.
  - `<System>.<Context>.Presentation` — Thin Web API controllers delegating to CQRS handlers, global `IExceptionHandler` (RFC 9457), idempotency filters, HTTP request contracts, and `Program.cs`.
- **CQRS feature layout:** Put each command/query contract and handler together under `.Application/Features/<Feature>/`; handlers depend on application repository/port interfaces and domain types only. Controllers invoke handlers and do not contain business workflow logic.

## 6. Domain Model Rules (`.Domain`)
- **Encapsulation (`FF-02`):** NEVER use `public set` on entities, aggregates, or value objects; use `private set` or `{ get; }`.
- **Collections & Constructors:** Store collections in `private readonly List<T> _items = new();` exposed as `IReadOnlyCollection<T>`. Include a parameterless `private` constructor for ORM materialization.
- **Persistence Ignorance (`FF-01`):** NEVER use EF Core or serialization attributes (`[Key]`, `[Table]`, `[Column]`, `[ForeignKey]`) in `.Domain`.
- **Types & Invariants:** Prefer strongly-typed IDs and Value Objects over raw primitives in Core domains. Enforce invariants inside Aggregate methods and signal violations via dedicated exceptions inheriting from `DomainException` with a unique `snake_case` `Code` (e.g., `cart.value_too_low`).

## 7. Persistence & Anti-Corruption Layer (`.Infrastructure`)
- **EF Core `DbContext` & Providers:**
  - Expose `DbSet<T>` ONLY for Aggregate Roots (never child entities) and load mappings via `modelBuilder.ApplyConfigurationsFromAssembly(...)`.
  - Inject `DbContextOptions<T>` via constructor and configure SQL Server (`MigrationsHistoryTable("__EFMigrationsHistory", "<schema>")`) in `DependencyInjection.AddInfrastructure(IConfiguration)`.
  - **Anti-patterns:** Never override `OnConfiguring(...)` with hardcoded connection strings, and never commit production passwords to `appsettings.json` (use User Secrets or environment variables). EF Core `InMemory` providers and repository mocks are strictly prohibited in integration tests: integration tests MUST start the real relational database (preferably through Testcontainers), use the real `DbContext`, and exercise the real repository implementations.
- **Lifetime, Concurrency & Startup Scope:**
  - Register `DbContext`, `Sql*Repository`, and `I*DataSeeder` as `Scoped` (NEVER `Singleton`). Never run concurrent operations (e.g., `Task.WhenAll`) against the same `DbContext` instance.
  - Resolve scoped persistence services in `Program.cs` using `await using var scope = app.Services.CreateAsyncScope();` and `await` them (never resolve from root `app.Services`, and never block with `.Wait()` / `.Result`).
- **Fluent API Mapping (`Persistence/Configurations/`):**
  - Keep all relational mapping in external `IEntityTypeConfiguration<T>` classes (Data Annotations are acceptable only on `.Presentation` Request DTOs).
  - Configure `.ValueGeneratedNever()` on application-generated `Guid` / strongly-typed IDs (and owned child keys) to prevent `DbUpdateConcurrencyException`.
  - Map child collections via `OwnsMany(...)` with a shadow FK (`WithOwner().HasForeignKey(...)`), `.Navigation(...).HasField("_items").UsePropertyAccessMode(PropertyAccessMode.Field)`, and `.Ignore(...)` on computed domain properties.
  - Always specify `.HasPrecision(18, 2)` on monetary `decimal` columns.
  - Map single-field VOs / strongly-typed IDs with `.HasConversion(vo => vo.Value, v => new Vo(v))` (adding `.HasIndex(...).IsUnique()` on unique natural keys); flatten multi-field VOs with `.ComplexProperty(...)` (default for required VOs / `readonly record struct`) or `.OwnsOne(...)` (nested inside `OwnsMany`); store enums/state machines as strings via `.HasConversion<string>().HasMaxLength(32)` (never raw `int`).
- **Aggregate Repositories & CQRS Read/Write Separation:**
  - Create one repository per Aggregate Root (`I*Repository` in `.Application`, `internal sealed Sql*Repository` in `.Infrastructure`); never create repositories for child entities, and replace any temporary in-memory dictionary repository with `Sql*Repository` registered as `Scoped`.
  - **Write Path (`GetByIdAsync` for mutation):** Load the full aggregate graph with change tracking enabled (NEVER `.AsNoTracking()`) and `.Include(...)` child collections. In `SaveAsync`, check `_dbContext.Entry(entity).State == EntityState.Detached` to `AddAsync` new aggregates and skip redundant `AnyAsync` round-trips before `SaveChangesAsync()`.
  - **Read Path (Query handlers & list reads):** Bypass domain aggregates completely (or use `.AsNoTracking()` on read-only repository list methods), and project directly in SQL (`.Select(x => new ...Dto(...))`) to flat read DTOs.
  - **Anti-patterns:** NEVER return `IQueryable<T>` from repositories (always return materialized `Task<T?>` / `Task<IReadOnlyList<T>>`), and avoid N+1 queries by eager-loading with `.Include(...)` or projecting in SQL.
- **Idempotent Data Seeding (`Persistence/Seeders/`):**
  - Run a `Scoped` `I*DataSeeder` in `Program.cs` only under `app.Environment.IsDevelopment()` inside `CreateAsyncScope()`.
  - Gate schema setup by provider (`if (_dbContext.Database.IsRelational()) await _dbContext.Database.MigrateAsync(ct); else await _dbContext.Database.EnsureCreatedAsync(ct);`)—NEVER call `EnsureCreatedAsync()` on a relational DB using migrations (it skips `__EFMigrationsHistory` and breaks `MigrateAsync()`).
  - Ensure idempotency (`if (await _dbContext.<Roots>.AnyAsync(ct)) return;`) and seed at least 2 starter aggregates (covering happy-path and invariant-boundary test cases) exclusively through Domain constructors/methods so invariants are validated (reserve `HasData()` for small static dictionary tables only).
- **Anti-Corruption Layer (`FF-04`):** Place port interfaces (`I*Port`) in `.Domain/Ports/` or `.Application/Ports/` per `context-map.md`, using only our domain types in signatures. Trap foreign DTOs (`*_DTO`) and error codes inside `.Infrastructure/Acl/` using 3 `internal sealed` classes:
  - `*Translator`: pure mapping using `CultureInfo.InvariantCulture` (zero I/O).
  - `*Adapter`: I/O communication via `IHttpClientFactory`.
  - `*Acl`: facade implementing `I*Port`.
- **Tolerant Reader (Consumer Side):** Never share contract `.dll` assemblies across contexts. Deserialize responses into minimal `internal sealed record` DTOs, ignore unknown JSON fields, and map foreign status strings defensively with a fallback (never throw `JsonException` on unknown enum values).

## 8. Contract-First REST API & Error Handling (`.Presentation` & `docs/contracts/`)
- **Contract-First OpenAPI 3.1:** Author `docs/contracts/openapi-<service>.yaml` before writing controllers or HTTP clients. Encode Value Object rules directly in JSON Schema Draft 2020-12 (`format: uuid`, `pattern`, `minimum`, `maximum`, `enum`) and set `additionalProperties: false` on all Request schemas.
- **Endpoint and DTO Alignment:** Every HTTP route, HTTP method, status code, request DTO, response DTO, header, path parameter, and query parameter MUST strictly align with the applicable `docs/contracts/openapi-*.yaml` document. Controllers and DTOs MUST NOT introduce fields, routes, methods, response shapes, or status codes that are absent from or conflict with the contract. Contract drift requires updating the source-of-truth OpenAPI document first, then adding or updating CDC tests, then changing implementation; silently deviating from OpenAPI is prohibited.
- **Versioning & Compatibility:** Use URI path versioning (`/api/v1/...`). Never rename/remove response fields, change types, add new `required` request fields, or tighten validation inside `/v1/`. Retire old endpoints via `Deprecation: true` and `Sunset` headers (RFC 8594).
- **Business Intent Resources (RMM Level 2+):** Never expose anemic `PUT` endpoints that let clients overwrite aggregate state directly. Model state transitions as noun sub-resources matching Ubiquitous Language commands (e.g., `POST /api/v1/applications/{id}/submission`, `POST /api/v1/orders/{id}/cancellation`).
- **Idempotency (RFC 9110):** Require the `Idempotency-Key` header (`format: uuid`) on state-mutating `POST` commands. Persist `(Key, RequestHash, StatusCode, ResponseBody)` in the same SQL transaction as the domain mutation. Return cached responses on identical retries; reject payload mismatches with `409`/`422` (`IdempotencyKeyConflictException`).
- **RFC 9457 Problem Details & Tracing:**
  - Never return `200 OK` for failures, custom ad-hoc error payloads, or raw stack traces.
  - Controllers and handlers MUST NOT use `try/catch` for HTTP mapping. Handle exceptions centrally via `IExceptionHandler` and `IProblemDetailsService` returning `application/problem+json` with `type`, `title`, `status`, `detail`, `instance`, `errorCode` (`DomainException.Code`), and W3C `traceId` (`Activity.Current?.TraceId`), propagating `traceparent` across `IHttpClientFactory`.
  - **Status Code Mapping:** `400` (malformed JSON / invalid Value Object), `401`/`403` (auth/permissions), `404` (`*.not_found`), `409` (`*.state_conflict` / optimistic concurrency `ETag`), `422` (default `DomainException` invariant violation or `Idempotency-Key` payload conflict), `503`/`504` (downstream dependency failure / open circuit).

## 9. Cross-Context Resilience & Fault Tolerance (`.Infrastructure`)
- **HTTP Clients:** Always use `IHttpClientFactory` with Docker/Kubernetes service DNS names (never `new HttpClient()`, `localhost`, or the default 100s timeout).
- **Polly v8 Pipeline Order (Outer -> Inner):** Configure pipelines per `docs/architecture/resilience-policies.md` in strict order:
  1. **Fallback / Mapping:** Catches `BrokenCircuitException` or final timeout for graceful degradation (Stale Cache, Store & Forward background queue, or `503` + `Retry-After`).
  2. **Total Request Timeout:** Caps total budget across all attempts (`TotalTimeout > (MaxRetryAttempts + 1) * AttemptTimeout + Backoff`).
  3. **Retry (Exponential Backoff + Decorrelated Jitter):** Retries ONLY transient errors (`503`, `504`, `408`, `429`, network failures) on idempotent calls (or `POST` with `Idempotency-Key`). NEVER retry `400`, `401`, `403`, `404`, `409`, or `422`.
  4. **Circuit Breaker + Bulkhead:** Isolates concurrency/connection pools per dependency and fails fast (`0 ms`) when failure thresholds are breached.
  5. **Attempt Timeout:** Cuts individual hanging attempts early (e.g., `2.0 s`–`3.0 s`) so Retry can trigger.

## 10. Agent Workflow & Testing Conventions (`xUnit` Only)
- **Iteration Protocol (Plan -> Red -> Green):**
  1. **Plan & Contract:** Update `docs/contracts/openapi-*.yaml` and propose ports (`.Application/Ports` or `.Domain/Ports`), CQRS contracts, and `DomainException` types.
  2. **RED Phase:** Write `xUnit` tests first from Given-When-Then scenarios, OpenAPI schemas, and ACL tables (no NUnit/MSTest). Do not write tautological mock-mirroring tests; every domain invariant test must fail if its `throw` or `private set` guard is mutated.
  3. **GREEN Phase:** Write minimal production code to pass tests.
  4. **Verification:** Run `CleanArchitectureGuardTests` (`NetArchTest.Rules`) and all `xUnit` tests.
- **Test Naming & Isolation:** Mirror `src/Services/<Context>/...` under `tests/<Context>/...` and name every test `Check_<SubjectOrAction>_<ConditionOrInput>_Should<ExpectedResult>`. `.Domain.Tests` and `.Application.Tests` must be purely in-memory and pass (`Failed: 0`) via `dotnet test` without requiring a running SQL Server or network dependencies.
- **Required Fitness Functions (`FF-01..FF-06`):**
  - `FF-01`: `.Domain` has zero ORM/infrastructure/external dependencies.
  - `FF-02`: No `public set` on domain entities, aggregates, or Value Objects.
  - `FF-03` / `FF-04`: Layer dependency rules and ACL isolation (`*_DTO` types are `internal` to `.Infrastructure/Acl`).
  - `FF-05`: No cross-context references or cross-schema foreign keys.
  - `FF-06`: Consumer-Driven Contract (CDC) tests verified against `openapi-*.yaml`.
- **Deterministic Fault-Injection Tests:** Every resilient HTTP adapter must include `xUnit` tests using a scripted `HttpMessageHandler` verifying retry counts, `Idempotency-Key` preservation, non-retry on `400`/`422`, and circuit-breaker fail-fast behavior.
- **Current implementation note:** Preserve established HTTP contracts during internal CQRS migrations. New or intentionally versioned endpoints must follow `docs/contracts/openapi-*.yaml`; do not silently break an existing route to satisfy a future-facing convention.
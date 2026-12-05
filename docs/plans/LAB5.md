# LAB 5 Implementation Plan: REST Resource Catalog, Idempotency-Key & Error Architecture

## 1. Goal & Scope
Create [`docs/architecture/rest-and-error-catalog.md`](../architecture/rest-and-error-catalog.md) as the source-of-truth REST interface, `Idempotency-Key` execution, and RFC 9457 error-handling specification for **UniTask** before modifying OpenAPI contracts or Presentation/Infrastructure code.

This plan covers **Task 1 (Stage 1)** and aligns the supporting **Idempotency-Key** and **RFC 9457 Problem Details** architecture across the main microservice (`ApplicationFulfillment`) and its cooperating microservice (`TaskManagement`).

---

## 2. Repository Baseline (Observed State)
Before authoring `docs/architecture/rest-and-error-catalog.md`, the following existing artifacts and gaps were verified in the codebase:

1. **Main Microservice — `ApplicationFulfillment` (`Core` Subdomain):**
   - **State machine:** [`docs/architecture/stateDiagram-applicationLifecycle.md`](../architecture/stateDiagram-applicationLifecycle.md) defines `Application` lifecycle states: `Draft -> Open -> InProgress -> Completed / Cancelled`.
   - **Domain model:** [`Application.cs`](../../src/Services/ApplicationFulfillment/UniTask.ApplicationFulfillment.Domain/Aggregates/Application.cs) implements `AddTask`, `Publish`, `AssignExecutor`, `RecordPayment`, `ProcessPayments`, and `ApplyPlatformFee`, plus `Cart` and `Task` modeled in [`aggregates-and-invariants.md`](../architecture/aggregates-and-invariants.md) and [`context-map.md`](../architecture/context-map.md).
   - **External integration port:** [`IUniversityBillingPort.cs`](../../src/Services/ApplicationFulfillment/UniTask.ApplicationFulfillment.Domain/Ports/IUniversityBillingPort.cs) (`HoldEscrowAsync`), plus planned Stripe / UserIdentity integrations in `context-map.md`.
   - **Current gap:** `ApplicationFulfillment.Application`, `.Infrastructure`, and `.Presentation` currently contain only project templates (`Program.cs` has no controllers, OpenAPI YAML, or `IExceptionHandler` yet).
   - **Exception codes observed:** `application.modification_forbidden`, `application.invalid_fee_amount`, `application.platform_fee_not_applicable`, `ERP_ACCOUNTING_PERIOD_CLOSED`, `ERP_INSUFFICIENT_STUDENT_FUNDS`, plus spec'd exceptions (`EmptyApplicationPublishException`, `SelfAssignmentNotAllowedException`, `IncompleteTasksInApplicationException`, `InvalidCartApplicationSelectionException`).

2. **Cooperating Microservice — `TaskManagement` (`Supporting` Subdomain):**
   - **OpenAPI 3.1 contract:** [`docs/contracts/openapi-task-management.yaml`](../contracts/openapi-task-management.yaml) defines `/api/v1/tasks` (`GET`, `POST` -> `201 Created` + `Location`), `/api/v1/tasks/{id}/publication` (`POST` -> `204 No Content`), and deprecated legacy `/api/tasks/{id}/publish` (`PUT` -> `200 OK`).
   - **Domain aggregate:** [`Task.cs`](../../src/Services/TaskManagement/UniTask.TaskManagement.Domain/Aggregates/Task.cs) supports `Draft -> Published -> Assigned -> Completed / Cancelled` (`PublishTask`, `AssignToExecutor`, `SubmitCompletion`, `CancelTask`, `UpdateCost`).
   - **Presentation & errors:** [`TasksController.cs`](../../src/Services/TaskManagement/UniTask.TaskManagement.Presentation/Controllers/TasksController.cs), [`LegacyTasksController.cs`](../../src/Services/TaskManagement/UniTask.TaskManagement.Presentation/Controllers/LegacyTasksController.cs), and [`TaskManagementExceptionHandler.cs`](../../src/Services/TaskManagement/UniTask.TaskManagement.Presentation/TaskManagementExceptionHandler.cs) (`IExceptionHandler` + `ProblemDetails` with `errorCode` and `traceId`).
   - **Compatibility constraint:** `GET /api/v1/tasks` currently returns a raw JSON array verified by [`TaskManagementApiContractTests.cs`](../../tests/TaskManagement/UniTask.TaskManagement.Infrastructure.Tests/TaskManagementApiContractTests.cs). Per `AGENTS.md`, `/api/v1/tasks` must not silently break its existing response shape; the new paginated collection design should target `GET /api/v1/applications` (or a new paginated endpoint/version) while preserving `GET /api/v1/tasks` compatibility.

3. **Minor Naming/Convention Gaps to Flag in the Catalog:**
   - Existing `TaskManagement` exception codes (`task_not_found`, `task_already_published`, `invalid_task_data`) and ERP codes (`ERP_ACCOUNTING_PERIOD_CLOSED`, `ERP_INSUFFICIENT_STUDENT_FUNDS`) predate the `snake_case` dot-prefixed convention in `AGENTS.md` (`*.not_found`, `*.state_conflict`, `idempotency.*`). The error catalog will document both the canonical mapping rules and current implemented codes.
   - `TasksController.PublishTask` currently does not require `Idempotency-Key` in `openapi-task-management.yaml`; the catalog will mark where `Idempotency-Key` is required for state-mutating `POST` commands going forward.

---

## 3. Execution Plan for `docs/architecture/rest-and-error-catalog.md`

### Step 1 — Author Header, RMM Strategy & Anti-Pattern Guardrails
- State the **RMM Level 2** baseline across all UniTask microservices (`ApplicationFulfillment`, `TaskManagement`, `UserIdentity`) and document **RMM Level 3 (HATEOAS `_links`)** for client-facing `GET /api/v1/applications/{id}` responses so frontend clients do not duplicate `ApplicationStatus` transition rules.
- Explicitly prohibit anemic `PUT /api/v1/applications/{id}` or `PUT /api/v1/tasks/{id}` payloads that expose `status` or `totalPrice` directly; require noun-based intention sub-resources mapped 1:1 to CQRS commands.
- Note retirement status of legacy `PUT /api/tasks/{id}/publish` (marked `deprecated: true`; to retire via `Deprecation: true` and `Sunset` headers per RFC 8594).

### Step 2 — Build the REST Endpoint Catalog Table (>= 6 Endpoints, >= 3 Distinct `2xx` Codes)
Include a comprehensive table covering both **`ApplicationFulfillment`** (main microservice, derived directly from `stateDiagram-applicationLifecycle.md` + `context-map.md`) and **`TaskManagement`** (cooperating microservice, derived from `openapi-task-management.yaml` + `Task.cs`) with these exact columns:

`Microservice` | `HTTP Method & URI Path (/api/v1/...)` | `CQRS Command / Query` | `Initial State -> Target State` | `Success Code` | `Safe?` | `Idempotent?`

Planned endpoint rows (14 endpoints using **4** distinct `2xx` codes: `200`, `201`, `202`, `204`):

| Microservice | Method & URI | CQRS Command / Query | State Transition | Success Code | Safe? | Idempotent? |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `ApplicationFulfillment` | `POST /api/v1/applications` | `CreateApplicationCommand` | `(none) -> Draft` | `201 Created` (`Location: /api/v1/applications/{id}`) | No | Yes (via `Idempotency-Key`) |
| `ApplicationFulfillment` | `POST /api/v1/applications/{id}/tasks` | `AddTaskToApplicationCommand` | `Draft -> Draft` | `200 OK` | No | Yes (via `Idempotency-Key`) |
| `ApplicationFulfillment` | `DELETE /api/v1/applications/{id}/tasks/{taskId}` | `RemoveTaskFromApplicationCommand` | `Draft -> Draft` | `204 No Content` | No | Yes (by definition, RFC 9110) |
| `ApplicationFulfillment` | `POST /api/v1/applications/{id}/submission` | `PublishApplicationCommand` | `Draft -> Open` | `200 OK` | No | Yes (via `Idempotency-Key`) |
| `ApplicationFulfillment` | `POST /api/v1/applications/{id}/assignment` | `AssignExecutorCommand` | `Open -> InProgress` | `200 OK` | No | Yes (via `Idempotency-Key`) |
| `ApplicationFulfillment` | `POST /api/v1/applications/{id}/escrow-holds` | `HoldEscrowCommand` (ACL -> University ERP) | `InProgress -> InProgress` (escrow held) | `202 Accepted` (`Location` status/receipt) | No | Yes (via `Idempotency-Key`) |
| `ApplicationFulfillment` | `POST /api/v1/applications/{id}/completion` | `CompleteApplicationExecutionCommand` | `InProgress -> Completed` | `200 OK` | No | Yes (via `Idempotency-Key`) |
| `ApplicationFulfillment` | `POST /api/v1/applications/{id}/cancellation` | `CancelApplicationCommand` | `Draft \| Open \| InProgress -> Cancelled` | `200 OK` | No | Yes (via `Idempotency-Key`) |
| `ApplicationFulfillment` | `GET /api/v1/applications` | `GetApplicationsQuery` (incl. `Open` exploration) | `(read-only)` | `200 OK` | Yes | Yes (by definition) |
| `ApplicationFulfillment` | `GET /api/v1/applications/{id}` | `GetApplicationByIdQuery` (+ optional `_links`) | `(read-only)` | `200 OK` | Yes | Yes (by definition) |
| `TaskManagement` | `POST /api/v1/tasks` | `CreateTaskRequestCommand` | `(none) -> Draft` | `201 Created` (`Location: /api/v1/tasks`) | No | Yes (via `Idempotency-Key`) |
| `TaskManagement` | `POST /api/v1/tasks/{id}/publication` | `PublishTaskCommand` | `Draft -> Published` | `204 No Content` | No | Yes (via `Idempotency-Key`) |
| `TaskManagement` | `POST /api/v1/tasks/{id}/assignments` | `AssignTaskToExecutorCommand` | `Published -> Assigned` | `200 OK` | No | Yes (via `Idempotency-Key`) |
| `TaskManagement` | `GET /api/v1/tasks` | `ExploreTasksQuery` | `(read-only)` | `200 OK` | Yes | Yes (by definition) |

Also include a concise **State Machine -> Sub-resource Mermaid diagram** for `Application` showing how forbidden transitions (e.g., `AssignExecutor` in `Draft`, `AddTask` in `Open`, `Cancel` in `Completed`) map to `409 Conflict` / `422 Unprocessable Entity`.

### Step 3 — Design Collection Query, Cursor Pagination & API Style Selection
1. **Collection Endpoint:** `GET /api/v1/applications` (Read path using `.AsNoTracking()` + SQL projection per `AGENTS.md`).
2. **Pagination Strategy:** **Keyset / Cursor pagination** (opaque Base64URL cursor encoding `(CreatedAtUtc, Id)` or `(TotalPrice, Id)` depending on sort).
   - Justify vs Offset pagination (`page`/`pageSize`): avoids `OFFSET N` full scans on deep pages and prevents skipped/duplicate items when new student applications are published in real time.
3. **Allowed Parameters:**
   - **Filtering:** `status` (`Draft | Open | InProgress | Completed | Cancelled`), `requesterId` (`uuid`), `minPrice` (`>= 0`), `maxPrice` (`<= 100000`), `currency` (`PLN | EUR`).
   - **Sorting:** `sortBy` (`createdAt` default, `totalPrice`), `sortOrder` (`desc` default, `asc`), always with deterministic tie-breaker `id`.
   - **Limits:** `pageSize` default `20`, **`maxPageSize = 100`** (requests `> 100` or `< 1` rejected with `400 Bad Request`).
4. **JSON Response Envelope Example:** Include `items`, `pageSize`, `hasNextPage`, `nextCursor` (plus a concrete `GET /api/v1/applications?status=Open&pageSize=20&cursor=...` example).
5. **API Styles Comparison (REST vs gRPC vs GraphQL):**
   - **REST (OpenAPI 3.1 + JSON + RFC 9457):** Default for external client APIs, resource lifecycle mutations (`ApplicationFulfillment`, `TaskManagement`), HTTP caching, and `Idempotency-Key` semantics.
   - **gRPC (HTTP/2 + Protobuf):** Consider for high-frequency, low-latency internal synchronous calls where strict binary schemas matter—e.g., `ApplicationFulfillment -> UserIdentity` student eligibility/ban checks during `AssignExecutor` or bulk task cost validation against `TaskManagement`.
   - **GraphQL (BFF / Read Aggregation):** Consider only for a UI-facing aggregation gateway if student dashboards need to compose `Application` details + `TaskManagement` catalog templates + `UserIdentity` requester/executor profiles in one round-trip with client-driven field selection.

### Step 4 — Document `Idempotency-Key` Execution Architecture
1. **RFC 9110 Classification:** Group UniTask endpoints into Safe & Idempotent (`GET`), Unsafe & Idempotent by definition (`DELETE`, `PUT`), and Unsafe & Non-Idempotent requiring `Idempotency-Key` (`POST` commands).
2. **Persistence Model (Per-Context Isolation `FF-05`):**
   - Define `IdempotentRequests` table inside each owning Bounded Context schema (e.g. `app_fulfillment.IdempotentRequests`, `task_mgmt.IdempotentRequests`) — never in a shared table or external Redis decoupled from SQL commits.
   - Columns: `(IdempotencyKey [UUID], RequestPath)` composite PK, `RequestPayloadHash` (`char(64)` SHA-256), `Status` (`InProgress` | `Completed`), `ResponseStatusCode`, `ResponseBodyJson`, `CreatedAtUtc`, `ExpiresAtUtc` (24h TTL).
   - Explain atomic transaction guarantee: `IdempotentRequests` update and aggregate state `SaveChangesAsync()` commit in the same SQL transaction.
3. **4-Path Execution Flow (Mermaid Sequence Diagram):**
   - **Path 1 (First request):** Insert `InProgress` -> execute CQRS handler -> atomic commit (`Completed` + response snapshot) -> return `2xx`.
   - **Path 2 (Safe replay, `Completed` + matching SHA-256):** Skip handler -> return saved `ResponseStatusCode` + `ResponseBodyJson` + `Idempotent-Replayed: true`.
   - **Path 3 (Concurrent race, `InProgress`):** Return `409 Conflict` (`errorCode: idempotency.request_in_progress`) + `Retry-After: 2`.
   - **Path 4 (Payload mismatch, `Hash != RequestPayloadHash`):** Return `422 Unprocessable Entity` (`errorCode: idempotency.payload_mismatch`).
4. **Client-Side Golden Rule:**
   - `Idempotency-Key` (UUID v4) MUST be bound to the business intention (e.g., passed in command/request or derived deterministically from `(ApplicationId, Operation, Attempt)`) **before** entering the Polly v8 `Retry` pipeline—never generated inside the HTTP retry callback.

### Step 5 — Document RFC 9457 Error Catalog & Cross-Service Propagation
1. **Forbidden Anti-patterns:** No `try/catch` in controllers returning `400` for everything, no `200 OK` with `success: false`, no raw `500` stack traces for business invariants.
2. **Standard `application/problem+json` Schema:** `type` (`https://unitask.local/errors/{errorCode}`), `title`, `status`, `detail`, `instance`, `errorCode`, `traceId` (`Activity.Current?.TraceId`), and `errors` (for `400` schema/DTO validation).
3. **Complete Exception-to-HTTP Mapping & Retry Policy Table:**
   - `400 Bad Request` (`request.invalid` / `validation.contract_violation`) — malformed JSON, invalid `Idempotency-Key` UUID, `pageSize > 100`, `ArgumentException` -> **Retry: Forbidden**.
   - `404 Not Found` (`application.not_found`, `task_not_found`) -> **Retry: Forbidden**.
   - `409 Conflict` (`application.state_conflict`, `task.state_conflict`, `task_already_published`, `idempotency.request_in_progress`, optimistic concurrency) -> **Retry: Forbidden** (except `idempotency.request_in_progress` after `Retry-After`).
   - `422 Unprocessable Entity` (`empty_application_publish`, `self_assignment_not_allowed`, `application.modification_forbidden`, `incomplete_tasks_in_application`, `invalid_cart_application_selection`, `application.platform_fee_not_applicable`, `application.invalid_fee_amount`, `task.invalid_cost`, `task.task_amount_exceeded`, `task.time_limit_reached`, `ERP_ACCOUNTING_PERIOD_CLOSED`, `ERP_INSUFFICIENT_STUDENT_FUNDS`, `idempotency.payload_mismatch`) -> **Retry: Forbidden**.
   - `503 Service Unavailable` / `504 Gateway Timeout` (ERP/Stripe/DB outage, open Circuit Breaker) -> **Retry: Allowed only with `Idempotency-Key`** (per `resilience-policies.md`).
   - `500 Internal Server Error` (unhandled bug) -> hide stack trace, log with `traceId`.
4. **Cross-Microservice Propagation:**
   - Show how an ACL HTTP adapter deserializes `application/problem+json` from a cooperating service (`TaskManagement` / `UserIdentity` / Billing), propagates `traceparent` -> `traceId`, translates `422` into a non-retriable domain exception, and lets `503`/`504` trigger Polly `Retry` with the identical `Idempotency-Key`.

---

## 4. Verification Checklist (Once `rest-and-error-catalog.md` Is Written)
1. **Endpoint completeness:** Table contains `>= 6` endpoints across `ApplicationFulfillment` and `TaskManagement`, with all 7 required columns.
2. **RMM & HTTP compliance:** Zero anemic `PUT` endpoints; `>= 3` distinct `2xx` codes (`200`, `201` + `Location`, `202`, `204`) deliberately justified.
3. **Pagination & API styles:** Keyset/cursor pagination, filter/sort whitelist, `maxPageSize <= 100`, JSON envelope (`items`, `pageSize`, `hasNextPage`, `nextCursor`), and REST vs gRPC vs GraphQL analysis included.
4. **Idempotency & Error consistency:** Covers all 4 `Idempotency-Key` server paths, client key-generation rule, RFC 9457 fields, and aligns with [`stateDiagram-applicationLifecycle.md`](../architecture/stateDiagram-applicationLifecycle.md), [`context-map.md`](../architecture/context-map.md), [`resilience-policies.md`](../architecture/resilience-policies.md), [`openapi-task-management.yaml`](../contracts/openapi-task-management.yaml), and [`AGENTS.md`](../../AGENTS.md).
5. **Follow-up code/contract tasks (subsequent steps after plan approval):**
   - Author `docs/contracts/openapi-application-fulfillment.yaml` and update `docs/contracts/openapi-task-management.yaml` (add `Idempotency-Key` header, `409`, and RFC 9457 `ProblemDetails` schemas).
   - Add `IdempotentRequest` persistence, `IdempotencyFilter`, `ApplicationFulfillmentExceptionHandler`, and xUnit contract/idempotency tests, then verify `dotnet build UniTask.slnx --configuration Release` and `dotnet test UniTask.slnx --configuration Release --no-build`.

### Acceptance criteria for Task 1 (Definition of Done)

1. **Consistency with the state machine from Lab 2:** The endpoint table contains at least 6 REST endpoints that map transitions from `stateDiagram-*.md` through intention sub-resources (RMM Level 2/3). It documents at least 3 distinct `2xx` success codes and includes a pagination specification for the collection endpoint.
2. **Completeness of the `Idempotency-Key` architecture:** The Mermaid sequence diagram contains all 4 execution paths, identified as Path 1 through Path 4. The `IdempotentRequests` table schema is defined, including its atomic transaction with the aggregate, and the rule for passing the key deterministically before the `Retry` loop is explicit.

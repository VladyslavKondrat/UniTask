# REST Resource, Idempotency, and Error Catalog

## 1. Purpose and status

This document is the design source of truth for the REST resources, the
`Idempotency-Key` execution model, and RFC 9457 error handling of UniTask.
It describes the intended contract for ApplicationFulfillment and
TaskManagement, while keeping existing HTTP behavior explicit until a versioned
contract change is approved.

The endpoint catalog is a **target design**, not a claim that every route is
implemented. TaskManagement currently implements only the create, publish, and
explore routes described in its OpenAPI contract. ApplicationFulfillment has
domain types and a billing port, but does not yet have its REST controllers,
OpenAPI contract, or exception handler. UserIdentity has no published HTTP
contract in this repository. Contract and runtime implementation changes remain
follow-up work.

### Source documents and constraints

- The Application lifecycle and forbidden operations come from
  [stateDiagram-applicationLifecycle.md](./stateDiagram-applicationLifecycle.md)
  and the invariants in
  [aggregates-and-invariants.md](./aggregates-and-invariants.md).
- Context ownership, the ERP boundary, and Shared Kernel limits come from
  [context-map.md](./context-map.md),
  [shared-kernel.md](./shared-kernel.md), and
  [ADR 0001](./adr/0001-shared-kernel.md).
- TaskManagement's current routes and response shapes come from
  [openapi-task-management.yaml](../contracts/openapi-task-management.yaml),
  `TasksController`, `LegacyTasksController`, and the API contract tests.
- Cross-context retry behavior follows
  [resilience-policies.md](./resilience-policies.md).
- API compatibility, RFC 9457 fields, and status-code conventions follow
  [AGENTS.md](../../AGENTS.md).

## 2. REST style and resource rules

UniTask APIs use URI versioning (`/api/v1`) and REST Level 2 as the baseline:
resources use nouns, HTTP methods communicate the operation, and
representations use JSON. State changes are expressed as business-intention
sub-resources, not as clients overwriting aggregate state.

### Resource Modeling Maturity

- **RMM Level 2:** Use resources and HTTP verbs for the public APIs of
  ApplicationFulfillment, TaskManagement, and, once it has an API,
  UserIdentity.
- **RMM Level 3:** ApplicationFulfillment's planned
  `GET /api/v1/applications/{id}` representation may include HATEOAS `_links`.
  The available links must reflect the current Application state and allowed
  transitions so clients do not duplicate the lifecycle state machine.
- **Not used:** GraphQL and gRPC are not replacements for the public REST
  lifecycle APIs. Their potential internal or UI aggregation use cases are
  described in section 5.

Do not expose an anemic `PUT /api/v1/applications/{id}` or
`PUT /api/v1/tasks/{id}` that accepts client-owned `status`, `totalPrice`, or
other aggregate state. Use intention-based routes such as
`POST /api/v1/applications/{id}/submission` and
`POST /api/v1/tasks/{id}/publication`, each mapped to one application command.

The existing `PUT /api/tasks/{id}/publish` route is a legacy compatibility
exception, not the pattern for new APIs. It is marked deprecated in the
TaskManagement OpenAPI contract. When retirement is scheduled, responses must
also include `Deprecation: true` and a `Sunset` date in accordance with RFC 8594.
Those response headers are a follow-up implementation; they are not currently
emitted by `LegacyTasksController`.

## 3. Endpoint catalog

The following 14 rows are the planned catalog. ApplicationFulfillment and the
TaskManagement assignment route are proposed routes; they are not currently
implemented. The collection contract for TaskManagement is the exception:
`GET /api/v1/tasks` already returns a raw JSON array and must keep that shape.

`Safe?` and `Idempotent?` use HTTP semantics from RFC 9110. A state-changing
`POST` is not inherently idempotent; the target API makes a POST command
effectively replay-safe only when the required `Idempotency-Key` handling is
implemented.

| Microservice | HTTP Method & URI Path (/api/v1/...) | CQRS Command / Query | Initial State -> Target State | Success Code | Safe? | Idempotent? |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `ApplicationFulfillment` | `POST /api/v1/applications` | `CreateApplicationCommand` | `(none) -> Draft` | `201 Created` (`Location: /api/v1/applications/{id}`) | No | Yes, with `Idempotency-Key` |
| `ApplicationFulfillment` | `POST /api/v1/applications/{id}/tasks` | `AddTaskToApplicationCommand` | `Draft -> Draft` | `200 OK` | No | Yes, with `Idempotency-Key` |
| `ApplicationFulfillment` | `DELETE /api/v1/applications/{id}/tasks/{taskId}` | `RemoveTaskFromApplicationCommand` | `Draft -> Draft` | `204 No Content` | No | Yes, by HTTP semantics |
| `ApplicationFulfillment` | `POST /api/v1/applications/{id}/submission` | `PublishApplicationCommand` | `Draft -> Open` | `200 OK` | No | Yes, with `Idempotency-Key` |
| `ApplicationFulfillment` | `POST /api/v1/applications/{id}/assignment` | `AssignExecutorCommand` | `Open -> InProgress` | `200 OK` | No | Yes, with `Idempotency-Key` |
| `ApplicationFulfillment` | `POST /api/v1/applications/{id}/escrow-holds` | `HoldEscrowCommand` (University Billing ACL) | `InProgress -> InProgress` (escrow operation accepted) | `202 Accepted` (`Location` identifies operation status/receipt) | No | Yes, with `Idempotency-Key` |
| `ApplicationFulfillment` | `POST /api/v1/applications/{id}/completion` | `CompleteApplicationExecutionCommand` | `InProgress -> Completed` | `200 OK` | No | Yes, with `Idempotency-Key` |
| `ApplicationFulfillment` | `POST /api/v1/applications/{id}/cancellation` | `CancelApplicationCommand` | `Draft, Open, or InProgress -> Cancelled` | `200 OK` | No | Yes, with `Idempotency-Key` |
| `ApplicationFulfillment` | `GET /api/v1/applications` | `GetApplicationsQuery` (including Open exploration) | `(read-only)` | `200 OK` | Yes | Yes, by HTTP semantics |
| `ApplicationFulfillment` | `GET /api/v1/applications/{id}` | `GetApplicationByIdQuery` (optional `_links`) | `(read-only)` | `200 OK` | Yes | Yes, by HTTP semantics |
| `TaskManagement` | `POST /api/v1/tasks` | `CreateTaskRequestCommand` | `(none) -> Draft` | `201 Created` (`Location` is currently `/api/v1/tasks`) | No | Yes, with `Idempotency-Key` in the target contract |
| `TaskManagement` | `POST /api/v1/tasks/{id}/publication` | `PublishTaskCommand` | `Draft -> Published` | `204 No Content` | No | Yes, with `Idempotency-Key` in the target contract |
| `TaskManagement` | `POST /api/v1/tasks/{id}/assignments` | `AssignTaskToExecutorCommand` | `Published -> Assigned` | `200 OK` | No | Yes, with `Idempotency-Key` |
| `TaskManagement` | `GET /api/v1/tasks` | `ExploreTasksQuery` | `(read-only)` | `200 OK` (existing raw JSON array) | Yes | Yes, by HTTP semantics |

The table deliberately retains 200, 201, 202, and 204. `202 Accepted` is
appropriate for escrow only if the future contract treats the hold as
asynchronous and supplies a status/receipt resource in `Location`. The current
`IUniversityBillingPort.HoldEscrowAsync` returns an `EscrowReceipt`; `Async` by
itself does not mean the operation is queued. If the eventual endpoint waits
for the ERP result, use a synchronous success response instead and update the
OpenAPI contract and this catalog together.

The TaskManagement `POST /api/v1/tasks` implementation currently returns
`201 Created` with a `Location` header pointing to `/api/v1/tasks`. The
TaskManagement OpenAPI contract only types `Location` as a URI reference and
does not fix its value. A future contract review should decide whether it points
to the created item URI; do not change the current response silently.

### Application lifecycle and intention routes

The planned Application transition routes follow the five states defined in
`stateDiagram-applicationLifecycle.md`. State conflicts are distinct from
business-invariant violations:

- Return `409 Conflict` when the requested transition is not allowed from the
  current state, such as assigning an Application in `Draft`, adding a task
  after leaving `Draft`, or cancelling a `Completed` Application.
- Return `422 Unprocessable Entity` when the operation is meaningful in the
  current state but its business preconditions fail, such as publishing an
  empty/zero-total Application, self-assignment, or completing while tasks
  remain unfinished.
- Return `404 Not Found` when the addressed aggregate or child resource does
  not exist.

```mermaid
stateDiagram-v2
    [*] --> Draft : POST /applications
    Draft --> Draft : POST /{id}/tasks
    Draft --> Draft : DELETE /{id}/tasks/{taskId}
    Draft --> Open : POST /{id}/submission
    Open --> InProgress : POST /{id}/assignment
    InProgress --> Completed : POST /{id}/completion
    Draft --> Cancelled : POST /{id}/cancellation
    Open --> Cancelled : POST /{id}/cancellation
    InProgress --> Cancelled : POST /{id}/cancellation

    note right of Draft
        Assign or complete in Draft: 409
        Publish without tasks or positive total: 422
    end note
    note right of Open
        Add/remove tasks after Draft: 409
        Assign requester as executor: 422
    end note
    note right of Completed
        Cancel or mutate: 409
    end note
```

The diagram summarizes API intent; the source state machine remains
authoritative for guards such as requester identity, mutual cancellation
agreement, and all-task completion. The current Application aggregate is not
yet a complete implementation of every transition in the state-machine
document.

### TaskManagement compatibility boundary

The existing TaskManagement API is documented in OpenAPI 3.1:

- `GET /api/v1/tasks` returns a raw JSON array. Do not wrap it in a pagination
  envelope or change its response type in `/v1`.
- `POST /api/v1/tasks` returns `201 Created`.
- `POST /api/v1/tasks/{id}/publication` returns `204 No Content`.
- Legacy `/api/tasks` routes remain available; legacy
  `PUT /api/tasks/{id}/publish` returns `200 OK` and is marked deprecated.
- TaskManagement's aggregate supports `Draft -> Published -> Assigned ->
  Completed` and cancellation, but assignment/completion/cancellation REST
  routes are not currently part of its OpenAPI contract.

Cursor pagination in this document applies to the proposed
`GET /api/v1/applications`; it does not change `GET /api/v1/tasks`.

## 4. Application collection, cursor pagination, and API style

### Collection read path

The proposed `GET /api/v1/applications` is a query/read path. It must use
`.AsNoTracking()` and project directly to a flat response DTO in SQL; it must
not load full aggregates for list reads or return `IQueryable<T>` from a
repository.

Filtering and ordering are allow-listed:

| Parameter | Allowed values / behavior |
| --- | --- |
| `status` | `Draft`, `Open`, `InProgress`, `Completed`, `Cancelled` |
| `requesterId` | UUID |
| `minPrice` | Decimal greater than or equal to 0 |
| `maxPrice` | Decimal no greater than 100000 |
| `currency` | `PLN` or `EUR` |
| `sortBy` | `createdAt` (default) or `totalPrice` |
| `sortOrder` | `desc` (default) or `asc` |
| `pageSize` | Default 20; minimum 1; `maxPageSize = 100` |
| `cursor` | Opaque Base64URL continuation token |

Requests with `pageSize < 1` or `pageSize > 100`, unsupported filter/sort
values, or malformed cursors return `400 Bad Request`.

Use keyset/cursor pagination rather than offset pagination. The opaque cursor
encodes the last sort value and `Id`: `(CreatedAtUtc, Id)` for `createdAt`, or
`(TotalPrice, Id)` for `totalPrice`. `Id` is the deterministic tie-breaker.
Keyset pagination avoids deep `OFFSET N` scans and reduces skipped/duplicate
items as new applications are published while a client pages through results.
The cursor is a continuation token, not an authorization credential.

Example request:

```http
GET /api/v1/applications?status=Open&pageSize=20&cursor=eyJjcmVhdGVkQXRVdGMiOi...
```

Example response envelope (item fields are finalized in the later OpenAPI
contract):

```json
{
  "items": [],
  "pageSize": 20,
  "hasNextPage": true,
  "nextCursor": "eyJjcmVhdGVkQXRVdGMiOi..."
}
```

### REST, gRPC, and GraphQL

| Style | UniTask use |
| --- | --- |
| REST (OpenAPI 3.1, JSON, RFC 9457) | Default for external clients and resource lifecycle commands. Supports HTTP caching, versioned resource URLs, and the `Idempotency-Key` contract. |
| gRPC (HTTP/2, Protocol Buffers) | Consider only for high-frequency, low-latency internal synchronous calls with a clear need for strict binary schemas, such as eligibility checks from ApplicationFulfillment to UserIdentity or bulk task-cost validation against TaskManagement. No such gRPC integration is currently defined. |
| GraphQL | Consider only for a UI-facing BFF/read aggregation gateway if dashboards need to compose Application details, TaskManagement templates, and UserIdentity profiles in one client-selected query. It does not own lifecycle mutations. |

## 5. Idempotency-Key architecture

### HTTP method classification

| Operation type | Safe? | Idempotent by HTTP semantics? | UniTask rule |
| --- | --- | --- | --- |
| `GET` reads | Yes | Yes | No idempotency key; no state mutation. |
| `DELETE` | No | Yes | Repeating the deletion leaves the requested resource deleted; a repeated response may differ (for example 404). |
| `PUT` | No | Yes | No new anemic PUT routes; the deprecated legacy publish route remains only for compatibility. |
| State-mutating `POST` commands | No | No | Require a UUID `Idempotency-Key`; the same business intention and key must be reused for all retries. |

### Context-local persistence

Each owning Bounded Context stores idempotency records in its own schema and
database. Do not use a shared cross-context table or a Redis record that commits
independently from the SQL aggregate update.

| Column | Type / invariant |
| --- | --- |
| `IdempotencyKey` | UUID v4 from the client |
| `RequestPath` | Normalized versioned request path; paired with the key |
| `(IdempotencyKey, RequestPath)` | Composite `PRIMARY KEY` |
| `RequestPayloadHash` | `char(64)` lowercase hexadecimal SHA-256 of the canonical request payload and route identity |
| `Status` | `InProgress` or `Completed` |
| `ResponseStatusCode` | Final HTTP status for a completed request |
| `ResponseBodyJson` | Serialized response snapshot |
| `ResponseHeadersJson` | Replay-relevant response headers, including `Location` where present |
| `CreatedAtUtc` | UTC creation timestamp |
| `ExpiresAtUtc` | UTC expiry timestamp; default retention is 24 hours |

The context-local tables are named `app_fulfillment.IdempotentRequests` and
`task_mgmt.IdempotentRequests`; equivalent owning-context schemas must use their
own table and must not cross schema boundaries.

The initial `InProgress` reservation must be committed so concurrent requests
can observe it. After reservation, the application command executes. The
aggregate mutation, completed response snapshot, and transition of the
`IdempotentRequests` row to `Completed` are committed in the **same SQL
transaction**. A failed command transaction must not leave the aggregate
mutated with an uncompleted idempotency result. The runtime implementation must
define reservation cleanup/recovery for process failure and expired
`InProgress` records before enabling this design.

The SQL transaction covers only data owned by that context. It cannot
atomically commit a remote University Billing ERP, Stripe, or other service
side effect. Such adapters must propagate a stable downstream idempotency key
and follow the owning integration's resilience/consistency policy; do not claim
distributed exactly-once execution from a local SQL transaction.

### Four-path request flow

```mermaid
sequenceDiagram
    autonumber
    participant Client
    participant API as Context API
    participant Keys as IdempotentRequests
    participant Handler as CQRS handler
    participant DB as Context database

    alt Path 1 - first request
        Client->>API: POST command + Idempotency-Key
        API->>Keys: Insert InProgress reservation
        Keys-->>API: Reservation created and committed
        API->>Handler: Execute command
        Handler->>DB: Save aggregate mutation
        API->>Keys: Save response snapshot and set Completed
        Note over Keys,DB: Aggregate and Completed result commit in the same SQL transaction
        API-->>Client: 2xx response
    else Path 2 - completed safe replay with matching SHA-256
        Client->>API: Retry same key, path, and payload
        API->>Keys: Read Completed record and compare hash
        Keys-->>API: Saved status, body, and replayable headers
        Note over API,Handler: Skip CQRS handler
        API-->>Client: Saved response + Idempotent-Replayed: true
    else Path 3 - concurrent request while InProgress
        Client->>API: Concurrent request with same key and payload
        API->>Keys: Read reservation
        Keys-->>API: InProgress
        API-->>Client: 409 + idempotency.request_in_progress + Retry-After: 2
    else Path 4 - payload mismatch
        Client->>API: Request with same key/path and a different payload
        API->>Keys: Compare SHA-256 with RequestPayloadHash
        Keys-->>API: Hash mismatch
        API-->>Client: 422 + idempotency.payload_mismatch
    end
```

### Client retry rule

The client creates a UUID v4 key and binds it to the **business intention**
before entering the Polly `Retry` pipeline. It may be supplied in the command
or deterministically derived from `(ApplicationId, Operation, Attempt)`.
Every retry callback must reuse the same key and payload. The key must never be
generated inside the HTTP retry callback. A new key represents a new business
intention, not another transport attempt.

The TaskManagement OpenAPI contract does not yet require this header; making it
required on mutating POST commands is a follow-up contract change. The same
applies to ApplicationFulfillment, which does not yet have an OpenAPI contract.

## 6. RFC 9457 Problem Details and error catalog

All errors use `application/problem+json`. Controllers and handlers must not
map exceptions with broad `try/catch` blocks, return `200 OK` with
`success: false`, expose stack traces, or turn every failure into a generic
400. Presentation maps exceptions centrally through `IExceptionHandler` and
`IProblemDetailsService`.

### Problem Details shape

```json
{
  "type": "https://unitask.local/errors/application.state_conflict",
  "title": "Application state conflict",
  "status": 409,
  "detail": "The requested operation is not allowed in the current state.",
  "instance": "/api/v1/applications/00000000-0000-0000-0000-000000000001/submission",
  "errorCode": "application.state_conflict",
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "errors": {}
}
```

`type` is a stable URI derived from `errorCode`; `title` is a short
human-readable summary; `detail` is safe, actionable context; `instance` is
the request path. `errors` is included for field-level 400 contract/DTO
validation details. `traceId` uses `Activity.Current?.TraceId` with the
framework request trace identifier as a fallback. Never include secrets,
provider credentials, or stack traces in the response.

### Canonical exception-to-HTTP mapping

| HTTP status | Canonical error codes / examples | Retry policy |
| --- | --- | --- |
| `400 Bad Request` | `request.invalid`, `validation.contract_violation`; malformed JSON, invalid UUID `Idempotency-Key`, invalid cursor, invalid `pageSize`, request DTO validation, or request-level `ArgumentException` | Forbidden |
| `401 Unauthorized` | `security.unauthorized`; missing, expired, or invalid JWT authentication | Forbidden |
| `403 Forbidden` | `security.forbidden_access`; authenticated caller lacks required role/scope policy or does not own the addressed resource (IDOR / BOLA check) | Forbidden |
| `404 Not Found` | `application.not_found`, `task.not_found`, `resource.not_found`; addressed aggregate/resource does not exist | Forbidden |
| `409 Conflict` | `application.state_conflict`, `task.state_conflict`, `task_already_published`, `idempotency.request_in_progress`, optimistic concurrency/ETag conflict | Forbidden, except a client may retry `idempotency.request_in_progress` after the supplied `Retry-After` |
| `422 Unprocessable Entity` | `empty_application_publish`, `self_assignment_not_allowed`, `application.modification_forbidden`, `incomplete_tasks_in_application`, `invalid_cart_application_selection`, `application.platform_fee_not_applicable`, `application.invalid_fee_amount`, `task.invalid_cost`, `task.task_amount_exceeded`, `task.time_limit_reached`, `ERP_ACCOUNTING_PERIOD_CLOSED`, `ERP_INSUFFICIENT_STUDENT_FUNDS`, `idempotency.payload_mismatch` | Forbidden |
| `503 Service Unavailable` / `504 Gateway Timeout` | ERP/Stripe/dependency outage, open circuit, or exhausted dependency timeout | Retry only for transient failures and only when the operation is idempotent or the POST carries the same persisted `Idempotency-Key` |
| `500 Internal Server Error` | `server.unexpected_error`; unhandled defect (masked — never expose `exception.Message` or stack trace) | Do not expose details; log with `traceId` at `Error`; no automatic retry by default |

Use 409 for a command conflicting with the resource's current state; use 422
for a domain invariant violation where the request is well-formed but cannot
legally be fulfilled. For resource ownership violations (IDOR / BOLA), UniTask
uses `403 Forbidden` (`security.forbidden_access`) explicitly in this phase;
in high-security anti-enumeration mode, `404` may be used so a response does
not disclose whether another user's protected resource exists.

### Authentication, authorization, and exception-handling pipeline

- **AuthN / AuthZ (`bearerAuth`):** State-mutating endpoints require a signed
  JWT Bearer token (`[Authorize]`) and validate `Issuer`, `Audience`,
  `Lifetime` (`ClockSkew = 30 s`), and signing key with `MapInboundClaims = false`.
  Client identity (`RequesterId` / `UserId`) must come exclusively from the
  verified token `sub` claim via `ICurrentUserContext.GetRequiredUserId()` —
  never from the request body, query string, or public `X-User-Id` header.
- **Public read catalog:** Existing `GET /api/v1/applications` and
  `GET /api/v1/applications/{id}` read endpoints remain public projections
  (excluding `requesterId` / `executorId`) while write endpoints require
  `[Authorize]` and policy/ownership checks.
- **`IExceptionHandler` chain & log levels:** Register `DomainExceptionHandler`
  first (logs `4xx` domain/auth failures at `Warning` and delegates unknown
  exceptions by returning `false`) and `GlobalExceptionHandler` second (logs
  unexpected failures at `Error` and returns a masked `500` with
  `server.unexpected_error` and `traceId`).
- **Empty middleware status codes:** Enable `app.UseStatusCodePages()` together
  with `AddProblemDetails` customization so empty `401`, `403`, and `404`
  responses from auth/routing middleware return `application/problem+json`
  with `type`, `instance`, `errorCode`, and `traceId`.
- **Middleware order:** `UseExceptionHandler()` -> `UseStatusCodePages()` ->
  `UseAuthentication()` -> `UseAuthorization()` -> `MapControllers()`.

### Current code and naming compatibility

The canonical codes above are the target naming/mapping policy. Existing codes
are preserved until a separately reviewed compatibility change:

| Existing code / behavior | Current behavior | Catalog treatment |
| --- | --- | --- |
| `task_not_found` | TaskManagement currently maps its `TaskNotFoundException` to 404. | Preserve as a legacy code; prefer `task.not_found` for new contracts only after compatibility review. |
| `task_already_published` | Existing TaskManagement exception code. Its current exception handler maps base `DomainException` to 422. | State conflict should canonically be 409; explicitly map this code before the general DomainException case when implementation is updated. |
| `invalid_task_data` | Existing legacy TaskManagement domain code. | Preserve for existing responses; map request-contract failures to `request.invalid` only through a versioned/compatible change. |
| `task.state_conflict` | Current handler uses this code for `InvalidOperationException` and returns 409. | Keep as canonical state-conflict code. |
| `task.invalid_cost`, `task.task_amount_exceeded`, `task.time_limit_reached` | Existing TaskManagement domain codes. | Map to 422. |
| `application.modification_forbidden`, `application.invalid_fee_amount`, `application.platform_fee_not_applicable` | Existing ApplicationFulfillment domain codes. | Map invariant violations to 422. |
| `ERP_ACCOUNTING_PERIOD_CLOSED`, `ERP_INSUFFICIENT_STUDENT_FUNDS` | Existing ApplicationFulfillment ERP codes. | Preserve these external-integration codes for now and map to 422 when the centralized handler is added. |
| `EmptyApplicationPublishException`, `SelfAssignmentNotAllowedException`, `IncompleteTasksInApplicationException`, `InvalidCartApplicationSelectionException` | Defined in the architecture/domain specification; dedicated implementations are not present in the current Application aggregate. | Use the corresponding snake_case target codes from the canonical mapping table when implemented. |

TaskManagement currently centralizes handled exceptions in
`TaskManagementExceptionHandler`: `TaskNotFoundException` -> 404,
`DomainException` -> 422, `InvalidOperationException` -> 409 with
`task.state_conflict`, and `ArgumentException` -> 400 with `request.invalid`.
It writes `errorCode` and `traceId` extensions. Unknown exceptions are not
converted by this handler. This is existing behavior, not full compliance with
the canonical catalog: the handler does not yet implement all canonical
Problem Details fields/status mappings, and `task_already_published` currently
falls through the general 422 mapping.

### Cross-service propagation

An ACL adapter uses `IHttpClientFactory` and propagates W3C `traceparent`.
Downstream `application/problem+json` is parsed into a minimal internal
response model; foreign error DTOs and codes remain inside the Infrastructure
ACL. Translate downstream 422 business errors into non-retriable context
exceptions. Treat 503/504 and network failures as transient only under the
owning [resilience policy](./resilience-policies.md), and pass the identical
`Idempotency-Key` on every attempt.

```mermaid
sequenceDiagram
    participant Caller as ApplicationFulfillment
    participant ACL as Infrastructure ACL
    participant Downstream as TaskManagement or UserIdentity

    Caller->>ACL: Domain request + trace context + stable idempotency key
    ACL->>Downstream: HTTP request with traceparent
    alt Downstream 2xx
        Downstream-->>ACL: JSON response
        ACL-->>Caller: Translated domain result
    else Downstream 422
        Downstream-->>ACL: application/problem+json
        ACL-->>Caller: Non-retriable domain exception
    else Downstream 503 or 504
        Downstream-->>ACL: application/problem+json + Retry-After
        Note over ACL,Downstream: Polly may retry only when transient and idempotent
        ACL->>Downstream: Retry with the identical Idempotency-Key and trace context
    end
```

## 7. Follow-up implementation work

This document is Stage 1. It does not itself change runtime behavior. Before
implementing the target contract:

1. Add `docs/contracts/openapi-application-fulfillment.yaml` and update
   `openapi-task-management.yaml` to define required idempotency headers,
   response schemas, Problem Details, and status codes. Preserve existing
   TaskManagement v1 response shapes and legacy routes.
2. Resolve the open questions called out here: synchronous vs asynchronous
   escrow response, created-task `Location`, stale `InProgress` reservation
   recovery, and failure-result caching.
3. Implement context-local persistence and idempotency handling. Persist the
   aggregate mutation and completed response snapshot atomically within the
   owning context. External side effects require their own downstream
   idempotency/consistency strategy.
4. Add centralized exception handlers and update error/status mapping without
   breaking current contracts.
5. Add xUnit contract, replay/concurrency, and deterministic fault-injection
   tests. Verify TaskManagement's raw-array response and deprecated legacy
   route remain compatible.


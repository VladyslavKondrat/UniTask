# AI Execution Plan — Lab 7: Security (AuthN/AuthZ, JWT, IDOR), RFC 9457 Problem Details & Security Testing

This plan adapts [lab7-security-and-problem-details-summary.md](file:///c:/Users/user/source/repos/Electronics_shop_Prog_Project/cheatsheet/lab7-security-and-problem-details-summary.md) to the `UniTask` modular monolith (`net10.0`). Follow **Spec-Anchored Development** (`docs/` → tests → code) and stop at every **STOP / APPROVAL GATE**.

---

## Global Rules & Guardrails
- Treat `AGENTS.md`, `docs/architecture/*.md`, and `docs/contracts/openapi-*.yaml` as the single source of truth.
- **Clean Architecture (`FF-01..FF-05`):**
  - `.Domain` has zero EF Core, ASP.NET Core, JSON, or external NuGet dependencies.
  - `.Application` must **NOT** reference `Microsoft.AspNetCore.Http` or inject `IHttpContextAccessor`; read user identity only through an `ICurrentUserContext` port.
  - Mark handwritten exception handlers, adapters, and infrastructure implementations `internal sealed` (except `DependencyInjection` and EF tooling types).
- **Security Rules (Non-Negotiable):**
  - Never hardcode signing keys in C# or commit them to Git / `appsettings.json`. Use User Secrets locally and environment variables in CI/prod.
  - Never trust `RequesterId` / `UserId` / `CustomerId` from JSON body, query string, or public `X-User-Id` header. Always derive identity from the signed JWT `sub` claim via `ICurrentUserContext.GetRequiredUserId()`.
  - Never disable `[Authorize]` or `UseAuthorization()` in `Testing` or use a fake `Admin`-only auth handler.
  - Never return `exception.Message`, `exception.ToString()`, or `exception.StackTrace` on HTTP `500`.
  - Keep **zero `try-catch` blocks** in controllers.
- **Conventions:** `file-scoped namespaces`, `sealed` by default, `xUnit` only, test names matching `Check_<SubjectOrAction>_<ConditionOrInput>_Should<ExpectedResult>`.
- **Preserve Existing Behavior:** Do not silently leak `requesterId` / `executorId` into public `ApplicationDto` projections (verified by `ApplicationsApiTests`).

---

## Current Repository Baseline & Gap Audit

| Area | Current State in `UniTask` | Lab 7 Target |
| --- | --- | --- |
| **`UniTask.ApplicationFulfillment`** | Rich `Application` aggregate (`RequesterId`, `ExecutorId`, `Status`), CQRS commands (`CreateApplication`, `CancelApplication`, `DeleteApplication`, `PublishApplication`, `AssignExecutor`, etc.), read endpoints (`GET /api/v1/applications`, `GET /api/v1/applications/{id}`). No JWT, no `[Authorize]`, no `ICurrentUserContext`, no write endpoints wired in `ApplicationsController`. `ApplicationFulfillmentExceptionHandler` handles `DomainException` only (`Type = "about:blank"`), no `GlobalExceptionHandler`, no `UseStatusCodePages()`, no `CustomizeProblemDetails`. | Full JWT Bearer AuthN, `ICurrentUserContext`, anti-IDOR checks in write/private handlers, named policies, `DomainExceptionHandler` + `GlobalExceptionHandler`, unified RFC 9457 `application/problem+json`, and full 5-point security integration test suite. |
| **`UniTask.TaskManagement`** | `TasksController` (`GET /api/v1/tasks`, `POST /api/v1/tasks`, `POST /api/v1/tasks/{id}/publication`), `TaskManagementExceptionHandler` uses `LogInformation` & `WriteAsync` with no `Type`, no `GlobalExceptionHandler`, no JWT AuthN, no `UseStatusCodePages()`. | Align `TaskManagement` middleware order, JWT Bearer AuthN, policies, `DomainExceptionHandler` + `GlobalExceptionHandler`, and RFC 9457 responses (mirroring `ApplicationFulfillment`). |
| **`UniTask.UserIdentity`** | Stub (`internal class User {}` + template `Program.cs`). | Optional Phase 6: Login + short Access Token (`15 min`) + SHA-256 hashed Refresh Token rotation with reuse detection. |
| **`CleanArchitectureGuardTests`** | Enforces no EF/ASP.NET Core in `.Domain`, no `public set`, `DomainException` inheritance, `internal sealed` in `.Infrastructure`, no `*_DTO` leaks. Does **not** yet assert `.Application` has zero `Microsoft.AspNetCore` dependency. | Add `FF-03` guard ensuring `.Application` assemblies do not depend on `Microsoft.AspNetCore`. |

---

## Stage 1: Spec & Contract Alignment (OpenAPI 3.1 + Error Catalog)

1. Audit and update specs before touching code:
   - `docs/architecture/rest-and-error-catalog.md` — add `security.unauthorized` (`401`), `security.forbidden_access` (`403`), `validation.contract_violation` (`400`), `resource.not_found` (`404`), and `server.unexpected_error` (`500`) with RFC 9457 `type` URIs (`https://unitask.local/errors/{errorCode}`) and log levels.
   - `docs/contracts/openapi-application-fulfillment.yaml`:
     - Add `components.securitySchemes.bearerAuth` (`type: http`, `scheme: bearer`, `bearerFormat: JWT`).
     - Document `401`, `403`, `404`, `409`, `422`, and `500` `application/problem+json` responses on protected endpoints.
     - Document write endpoints needed for IDOR testing (e.g., `POST /api/v1/applications` without `requesterId` in body, `POST /api/v1/applications/{id}/cancellation`, `DELETE /api/v1/applications/{id}`, and admin/staff policy endpoint if applicable).
   - `docs/contracts/openapi-task-management.yaml` — add `bearerAuth` and `401`/`403`/`500` Problem Details responses for mutating endpoints.
2. **STOP / APPROVAL GATE:** Wait for user approval of the updated OpenAPI contracts, error codes, and endpoint authorization matrix (which routes are public vs `[Authorize]` vs policy-protected vs owner-checked).

### Proposed Authorization Matrix (`ApplicationFulfillment`)
| Endpoint | AuthN | Policy / Role | Resource Ownership (ABAC / IDOR) |
| --- | --- | --- | --- |
| `GET /api/v1/applications` | Public or `[Authorize]` *(confirm at gate)* | None | Open applications list (no `requesterId`/`executorId` exposed) |
| `GET /api/v1/applications/{id}` | `[Authorize]` *(or public for `Open` only)* | `CanReadApplications` | Confirm at gate whether `Draft`/private apps check `RequesterId == UserId \|\| Admin` |
| `POST /api/v1/applications` | `[Authorize]` | Authenticated (`Student`/`Admin`) | `RequesterId` set **exclusively** from JWT `sub` (never request body) |
| `POST /api/v1/applications/{id}/cancellation` | `[Authorize]` | Authenticated | `application.RequesterId == UserId \|\| IsInRole("Admin")`, else `ForbiddenAccessException` (`403`) |
| `DELETE /api/v1/applications/{id}` | `[Authorize]` | Authenticated | `application.RequesterId == UserId \|\| IsInRole("Admin")`, else `ForbiddenAccessException` (`403`) |
| `POST /api/v1/applications/{id}/admin-refund` *(or staff action if scoped)* | `[Authorize(Policy = ...)]` | `Admin` OR (`Support` + required `scope`) | Policy check returns `403` when missing role or scope |

---

## Stage 2: Architecture Guard (`FF-03`) & Domain Exception

1. **Architecture guard update:**
   - In `tests/Architecture/UniTask.Architecture.Tests/CleanArchitectureGuardTests.cs`, add a test:
     `Check_ApplicationAssemblies_AspNetCoreReferences_ShouldBeAbsent`
     verifying `.Application` projects do not reference `Microsoft.AspNetCore*`.
2. **Domain exception:**
   - Add `ForbiddenAccessException` in `src/Services/ApplicationFulfillment/UniTask.ApplicationFulfillment.Domain/Exceptions/ForbiddenAccessException.cs`:
     - Inherits from `DomainException`.
     - `public const string ErrorCode = "security.forbidden_access";`
   - (Mirror in `TaskManagement.Domain.Exceptions` when applying Stage 5.)
3. **Application identity port (zero ASP.NET Core deps):**
   - Add `ICurrentUserContext` in `src/Services/ApplicationFulfillment/UniTask.ApplicationFulfillment.Application/Ports/ICurrentUserContext.cs`:
     - `bool IsAuthenticated { get; }`
     - `Guid? UserId { get; }`
     - `string? Email { get; }`
     - `Guid GetRequiredUserId();`
     - `bool IsInRole(string role);`
     - `bool HasScope(string scope);`
4. Run `CleanArchitectureGuardTests` to verify `FF-01..FF-05` remain GREEN.
5. **STOP / APPROVAL GATE:** Confirm port contract and guard test pass before modifying handlers and Presentation.

---

## Stage 3: JWT Authentication, Identity Adapter & Policies (`.Presentation`)

Apply first to `UniTask.ApplicationFulfillment.Presentation`:

1. **Install NuGet package (matching `net10.0`):**
   ```powershell
   dotnet add src/Services/ApplicationFulfillment/UniTask.ApplicationFulfillment.Presentation package Microsoft.AspNetCore.Authentication.JwtBearer --version 10.*
   ```
2. **Create `Security/` classes:**
   - `JwtOptions.cs` (`public sealed class`, `SectionName = "Jwt"`):
     - `[Required] Issuer`
     - `[Required] Audience`
     - `[Required, MinLength(32)] SigningKey`
     - `[Range(1, 60)] AccessTokenMinutes = 15`
     - `[Range(1, 30)] RefreshTokenDays = 7`
   - `JwtTokenGenerator.cs` (`public sealed class` + `public sealed record TokenPair`):
     - Short claim names (`sub`, `email`, `jti`, `role`, `scope`), `DateTime.UtcNow`, `HmacSha256`.
     - `HashRefreshToken(string rawRefreshToken)` using `SHA256.HashData` + `Convert.ToHexString` (for `UserIdentity` / refresh token rotation).
   - `HttpCurrentUserContext.cs` (`internal sealed class : ICurrentUserContext`):
     - Uses `IHttpContextAccessor`.
     - Reads `"sub"`, `"email"`, `"role"`, `"scope"` directly (depends on `MapInboundClaims = false`).
     - `GetRequiredUserId()` throws `UnauthorizedAccessException` if `"sub"` is missing or not a valid `Guid` (never returns `Guid.Empty`).
     - `HasScope(string scope)` supports both separate `"scope"` claims and space-separated OAuth2 format (`"a b"`).
   - `AuthorizationPolicies.cs` (`public static class`):
     - Define named policy constants (e.g., `CanManageApplications`, `CanPerformSupportActions`).
3. **Configure User Secrets & non-secret config:**
   - Initialize User Secrets for `.Presentation` and store `Jwt:SigningKey` (≥ 32 chars / 256 bits) **outside Git**.
   - Add only non-secret fields (`Issuer`, `Audience`, `AccessTokenMinutes`, `RefreshTokenDays`) to `appsettings.Development.json`.
   - Document `RS256/JWKS` as the production target for multi-service verification (`UserIdentity` holds private key; other services verify with public key only).
4. **Register AuthN/AuthZ in `Program.cs`:**
   - `AddOptions<JwtOptions>().BindConfiguration(JwtOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();`
   - `AddHttpContextAccessor()` + `AddScoped<ICurrentUserContext, HttpCurrentUserContext>();`
   - `AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(...)` with:
     - `options.MapInboundClaims = false;`
     - `ValidateIssuer = true`, `ValidateAudience = true`, `ValidateIssuerSigningKey = true`, `ValidateLifetime = true`
     - `ClockSkew = TimeSpan.FromSeconds(30);`
     - `NameClaimType = "sub"`, `RoleClaimType = "role"`
   - `AddAuthorizationBuilder()` with named policies.
5. **Anti-IDOR & Mass Assignment protection in Handlers & Controllers:**
   - Update `CreateApplicationHandler` / `ApplicationsController`: read `RequesterId` **only** from `_currentUser.GetRequiredUserId()` (no `RequesterId` field in request DTO).
   - Update `CancelApplicationHandler` (and `DeleteApplicationHandler`):
     - Check `application.RequesterId == currentUserId || _currentUser.IsInRole("Admin")`.
     - If denied, throw `ForbiddenAccessException` (`403`) **before** calling domain mutation methods.
     - Register command handlers in DI and expose `POST /api/v1/applications`, `POST /api/v1/applications/{id}/cancellation`, and `DELETE /api/v1/applications/{id}` with `[Authorize]` and zero `try-catch`.
   - Add a **policy-protected** endpoint check (RBAC + `scope` claim) if applicable to `ApplicationFulfillment` / `TaskManagement`.
6. **STOP / APPROVAL GATE:** Build solution and confirm clean compile before Stage 4.

---

## Stage 4: Global `IExceptionHandler` Chain & RFC 9457 Problem Details

1. **Refactor `ApplicationFulfillmentExceptionHandler.cs` → `DomainExceptionHandler.cs` (`internal sealed : IExceptionHandler`):**
   - Log domain/auth failures at `LogWarning` (never `LogError`).
   - Map explicitly:
     - `ForbiddenAccessException` → `403` (`security.forbidden_access`)
     - `UnauthorizedAccessException` → `401` (`security.unauthorized`)
     - `ApplicationNotFoundException` → `404` (`application.not_found`)
     - `ApplicationStateConflictException` / `ApplicationCancellationForbiddenException` / `ApplicationDeletionForbiddenException` / `ApplicationModificationForbiddenException` → `409` (`ex.Code`)
     - Other `DomainException` → `422` (`ex.Code`)
     - Unknown / technical exceptions → return `false` (fall through to `GlobalExceptionHandler`)
   - Set `Type = $"https://unitask.local/errors/{errorCode}"`.
   - Write via `_problemDetailsService.TryWriteAsync(...)`.
2. **Add `GlobalExceptionHandler.cs` (`internal sealed : IExceptionHandler`):**
   - Log full exception + stack trace server-side at `LogError`.
   - Return `500 Internal Server Error` with:
     - `Title = "An unexpected server error occurred"`
     - `Detail = "Could not process the request. Provide the traceId to support."`
     - `Type = "https://unitask.local/errors/server.unexpected_error"`
     - `Extensions["errorCode"] = "server.unexpected_error"`
   - **Zero** `exception.Message`, `exception.ToString()`, or `exception.StackTrace` in response body.
3. **Unify empty `401`/`403`/`404` responses in `Program.cs`:**
   - Configure `builder.Services.AddProblemDetails(options => { options.CustomizeProblemDetails = ... })` to populate:
     - `Instance = context.HttpContext.Request.Path`
     - `Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier`
     - Fallback `errorCode` and `Type` for `400` (`validation.contract_violation`), `401` (`security.unauthorized`), `403` (`security.forbidden_access`), `404` (`resource.not_found`).
   - Register handlers in exact order:
     1. `builder.Services.AddExceptionHandler<DomainExceptionHandler>();`
     2. `builder.Services.AddExceptionHandler<GlobalExceptionHandler>();`
4. **Enforce exact middleware order in `Program.cs`:**
   ```csharp
   app.UseExceptionHandler(); // 1. FIRST
   app.UseStatusCodePages();  // 2. Converts empty 401/403/404 to application/problem+json
   app.UseAuthentication();   // 3. AuthN (JWT)
   app.UseAuthorization();    // 4. AuthZ (Policies)
   app.MapControllers();
   ```
5. **Note on `403` vs `404` (Anti-Enumeration):** Confirm whether `ApplicationFulfillment` uses explicit `403 Forbidden` (default per Lab 7) for ownership failures.

---

## Stage 5: Mirror Alignment in `UniTask.TaskManagement`

Replicate Stages 3 & 4 cleanly in `UniTask.TaskManagement`:
- Add `Microsoft.AspNetCore.Authentication.JwtBearer` (`10.*`), `JwtOptions`, `HttpCurrentUserContext`, `ICurrentUserContext` (in `.Application/Ports`), `AuthorizationPolicies`, and `ForbiddenAccessException`.
- Refactor `TaskManagementExceptionHandler` to `DomainExceptionHandler` (`LogWarning`, `TryWriteAsync`, `Type` URI, `401`/`403` mapping) + add `GlobalExceptionHandler` (`LogError`, masked `500`).
- Add `CustomizeProblemDetails`, `UseStatusCodePages()`, `UseAuthentication()` before `UseAuthorization()`.
- Add `[Authorize]` / policy attributes on mutating endpoints in `TasksController` (confirm legacy route behavior in `LegacyTasksController` before changing it).

---

## Stage 6 (Optional / Follow-Up): Token Issuance & Refresh Token Rotation in `UniTask.UserIdentity`

If Lab 7 requires a working login/refresh endpoint inside the solution:
1. Build `POST /api/v1/auth/login` and `POST /api/v1/auth/refresh` in `UniTask.UserIdentity`.
2. Store only `SHA-256(refreshToken)` (`TokenHash`) in `UserIdentity`'s own DB schema (`__EFMigrationsHistory`, no cross-schema FKs).
3. Implement rotation (revoke `RT1`, issue `RT2`) + **reuse detection** (presenting revoked `RT1` revokes the entire session family and returns `401`).
4. Keep `AccessToken` short-lived (`15 min`) and `RefreshToken` (`7 days`, `RandomNumberGenerator.GetBytes(64)`).
5. Prefer `RS256` + `/.well-known/jwks.json` when deploying multi-service; keep `HS256` (≥ 256-bit secret) only for local single-service lab testing.

---

## Stage 7: Automated Security & Problem Details Tests (`Plan -> Red -> Green`)

### 7.1 Unit Tests (Pure In-Memory)
In `tests/ApplicationFulfillment/UniTask.ApplicationFulfillment.Application.Tests/`:
- `Check_CancelApplicationHandler_WhenCallerIsNotOwnerAndNotAdmin_ShouldThrowForbiddenAccessException`
- `Check_CancelApplicationHandler_WhenCallerIsOwner_ShouldCancelApplication`
- `Check_CancelApplicationHandler_WhenCallerIsAdmin_ShouldCancelApplication`
- `Check_DeleteApplicationHandler_WhenCallerIsNotOwnerAndNotAdmin_ShouldThrowForbiddenAccessException`
- `Check_CreateApplicationHandler_ShouldAssignRequesterIdFromCurrentUserContext`

### 7.2 Integration Tests (`WebApplicationFactory<Program>`)
In `tests/ApplicationFulfillment/UniTask.ApplicationFulfillment.Infrastructure.Tests/Security/`:
1. **`TestJwtTokenFactory.cs`** (real `JwtBearer` pipeline — **recommended**):
   - `CreateToken(userId, email, roles, scopes, notBeforeUtc, expiresUtc, signingKeyOverride)`
   - `CreateExpiredToken(userId)`
   - `CreateTokenWithInvalidSignature(userId)`
2. **Update `ApplicationFulfillmentApiFactory`:**
   - Inject `Jwt:Issuer`, `Jwt:Audience`, `Jwt:SigningKey` via `ConfigureAppConfiguration` (`AddInMemoryCollection`).
   - Do **NOT** disable `UseAuthorization()` or register an always-`Admin` handler.
   - *(Note: use Testcontainers `MsSqlContainer` when validating SQL-specific behavior; InMemory is acceptable only for pipeline/routing lab checks per `AGENTS.md`.)*
3. **Implement the 5-Point Security Test Matrix (`SecurityAndProblemDetailsTests.cs`):**
   - **Test 1 — Anonymous call:** `Check_ProtectedEndpoint_WithoutToken_ShouldReturn401ProblemDetails` (`401`, `application/problem+json`, `errorCode = "security.unauthorized"`, non-empty `traceId`).
   - **Test 2 — Expired & forged JWT:** `Check_ProtectedEndpoint_WithExpiredOrForgedToken_ShouldReturn401Unauthorized`.
   - **Test 3 — Policy / RBAC + Claims:** `Check_PolicyEndpoint_WithoutRequiredRoleOrScope_ShouldReturn403ProblemDetails`.
   - **Test 4 — Anti-IDOR (BOLA):** `Check_CancelApplication_WhenUserAAttacksUserBApplication_ShouldReturn403AndPreserveState`
     - User B creates application → User A attempts to cancel → expect `403` + `application/problem+json` + `security.forbidden_access` + `traceId`.
     - **Assert persisted state:** verify User B's application is **still** `Draft` (not `Cancelled`) in DB.
   - **Test 5 — `422` domain contract & `500` masking (CWE-209):**
     - `Check_PublishEmptyApplication_ShouldReturn422Rfc9457ProblemDetails` (`422`, `application/problem+json`, `type`, `errorCode`, non-empty `traceId`).
     - `Check_UnhandledException_ShouldReturnMasked500WithoutStackTrace` (via `WithWebHostBuilder` injecting throwing fake repository; assert `500`, `application/problem+json`, `server.unexpected_error`, `traceId`, and response body does **NOT** contain connection string secrets, `"StackTrace"`, or `"at UniTask."`).
4. Update existing `ApplicationsApiTests` only if endpoints become `[Authorize]` (pass valid JWT from `TestJwtTokenFactory` instead of disabling auth).

---

## Stage 8: Verification, DoD Checklist & Live Mutation Checks

### Build & Test Commands
```powershell
dotnet build UniTask.slnx --configuration Release
dotnet test UniTask.slnx --configuration Release --no-build
dotnet test UniTask.slnx --configuration Release --no-build --filter "FullyQualifiedName~CleanArchitectureGuardTests"
dotnet test tests/ApplicationFulfillment/UniTask.ApplicationFulfillment.Infrastructure.Tests --configuration Release --no-build --filter "FullyQualifiedName~Security" --logger "console;verbosity=normal"
dotnet format UniTask.slnx --verify-no-changes
```

### Definition of Done (DoD)
- [ ] OpenAPI 3.1 contracts & `rest-and-error-catalog.md` updated with `bearerAuth` and RFC 9457 error responses.
- [ ] `CleanArchitectureGuardTests` verifies zero `Microsoft.AspNetCore` in both `.Domain` and `.Application`.
- [ ] `JwtOptions` validated on start (`MinLength(32)`), signing key stored in User Secrets / env vars (never in Git).
- [ ] `MapInboundClaims = false`, `ClockSkew = 30s`, strict Issuer/Audience/Lifetime/SigningKey checks enabled.
- [ ] Middleware order verified: `UseExceptionHandler()` → `UseStatusCodePages()` → `UseAuthentication()` → `UseAuthorization()` → `MapControllers()`.
- [ ] `ICurrentUserContext` used in handlers; zero `RequesterId` accepted from client body/query; anti-IDOR check throws `ForbiddenAccessException` (`403`).
- [ ] `DomainExceptionHandler` (`LogWarning`) + `GlobalExceptionHandler` (`LogError`, masked `500`) wired via `IProblemDetailsService`. Zero `try-catch` in controllers.
- [ ] All 5 security integration tests + unit tests + architecture guards report `Failed: 0`.
- [ ] `git diff` audited for secrets, disabled auth checks, or stack-trace leaks.

### Optional Live Mutation Verification (Prove Tests Catch Regressions)
1. **IDOR guard check:** Temporarily comment out the `RequesterId != currentUserId` check in `CancelApplicationHandler` → run `--filter "FullyQualifiedName~Security"` → anti-IDOR test **must FAIL** → revert.
2. **500 masking check:** Temporarily put `Detail = exception.Message` in `GlobalExceptionHandler` → run masking test → CWE-209 assertion **must FAIL** → revert.
3. **Architecture guard check:** Temporarily add a `Microsoft.AspNetCore.Http` reference in `.Application` → `CleanArchitectureGuardTests` **must FAIL** → revert.

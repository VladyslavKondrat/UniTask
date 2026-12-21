# Lab 7 Summary: ASP.NET Core Security (AuthN/AuthZ, JWT, IDOR), RFC 9457 Problem Details & Security Testing

Comprehensive reference summary covering:
1. Authentication vs Authorization (AuthN vs AuthZ)
2. JWT (Bearer) Authentication, Key Choice (HS256 vs RS256), and Refresh Token Rotation
3. Policy-Based Authorization (RBAC/PBAC/ABAC), IDOR/BOLA Protection, and Clean Architecture (`ICurrentUserContext`)
4. Global Exception Handling (`IExceptionHandler`) and RFC 9457 Problem Details
5. Integration Testing Security & Problem Details in `WebApplicationFactory`

> **Note:** The source examples use the `EShop` reference project (`EShop.Ordering`, `EShop.Payments`). Apply the exact same patterns to your own bounded contexts (e.g., `UniTask`).

---

## 1. Authentication (AuthN) vs Authorization (AuthZ)

Mixing up AuthN and AuthZ causes wrong HTTP status codes (`401` vs `403`) and security bugs.

| Feature | Authentication (AuthN) | Authorization (AuthZ) |
| --- | --- | --- |
| **Goal** | Confirm **who** the caller is | Check **access rights** to an action and resource |
| **Key question** | *Who are you?* | *What are you allowed to do?* |
| **Pipeline order** | **First** (`app.UseAuthentication()`) | **Second** (`app.UseAuthorization()` + resource ownership check) |
| **Input data** | Password, 2FA/MFA, FIDO2/Passkey, certificate, JWT Bearer | Claims (`sub`, `role`, `scope`), policies, resource owner |
| **Builds / checks** | `HttpContext.User` / `ClaimsPrincipal` | Roles, scopes, policies, ownership (`order.CustomerId == UserId`) |
| **HTTP error code** | `401 Unauthorized` (no valid identity) | `403 Forbidden` (or `404 Not Found` in anti-enumeration mode) |
| **Real-life analogy** | Checking ID & ticket at concert gate | Checking wristband color for VIP / backstage |

### Two-Step Request Gate

```mermaid
flowchart LR
    Req["HTTP Request + Bearer JWT"] --> AuthN{"1. AuthN: Valid signature & expiry?"}
    AuthN -- "No (missing/expired/bad sig)" --> E401["401 Unauthorized"]
    AuthN -- "Yes (ClaimsPrincipal)" --> AuthZ{"2. AuthZ: Policy & ownership OK?"}
    AuthZ -- "No" --> E403["403 Forbidden"]
    AuthZ -- "Yes" --> OK["200 OK / 204 No Content"]
```

**Critical middleware rule:** Always call `app.UseAuthentication()` **before** `app.UseAuthorization()`. Reversing them causes every `[Authorize]` endpoint to return `401 Unauthorized` even with a valid JWT.

---

## 2. JWT (Bearer) Authentication, Signing Keys & Refresh Token Rotation

### Common AI-Generated Security Pitfalls (Avoid!)
- **Hardcoded or short signing keys** (e.g., `"secret_key_123"` in C# / Git) — anyone with repo access can forge an `Admin` token.
- **No expiry or 30-day stateless Access Tokens** — stolen tokens stay valid for a month and cannot be easily revoked.
- **Default `ClockSkew = 5 minutes`** and **`ValidateIssuer = false` / `ValidateAudience = false`** — accepts expired tokens for 5 extra minutes and accepts tokens from other apps.
- **Sensitive data in JWT Payload** — payload is only **Base64Url-encoded**, **NOT encrypted**. Never put passwords, SSN/PESEL, or API keys in claims.

### JWT Anatomy (RFC 7519)
Format: `HEADER.PAYLOAD.SIGNATURE` (three Base64Url-encoded parts separated by dots).
- **Header:** Token type (`JWT`) and signing algorithm (`HS256`, `RS256`, `ES256`).
- **Payload (Claims):** `sub` (UserId), `email`, `role`, `scope`, `iss` (issuer), `aud` (audience), `exp` (Unix expiry), `jti` (unique token ID).
- **Signature:** Cryptographic signature over `Header + "." + Payload` — tampering with any claim invalidates it.

### HS256 vs RS256 / ES256

| Feature | HS256 (Symmetric) | RS256 / ES256 (Asymmetric + JWKS) |
| --- | --- | --- |
| **Keys** | One shared secret (min **256 bits / 32 chars**) | Private key (IdP only) + Public key (`/.well-known/jwks.json`) |
| **Leak impact** | **Critical** — leaking secret from any service lets attacker forge any token | **Zero for forging** — public key can only verify, never sign |
| **Use case** | Single-service dev / quick local tests | Production microservices standard (Keycloak, Entra ID, Auth0, OpenIddict) |

### Short Access Token + Rotated Refresh Token Lifecycle (RFC 9700)
- **Access Token:** Short-lived (`15 min`), stateless JWT sent as `Authorization: Bearer <token>`.
- **Refresh Token:** Cryptographically random (`RandomNumberGenerator.GetBytes(64)`), long-lived (`7 days`), stored in SQL/Redis **only as a SHA-256 hash** (`SHA256.HashData` + `Convert.ToHexString`).
- **Normal rotation (`POST /api/v1/auth/refresh`):** Look up `SHA-256(RT1)` → revoke `RT1` → persist new `SHA-256(RT2)` → return new Access Token + `RT2`.
- **Reuse detection (breach!):** If an already-revoked `RT1` is presented again, **revoke the entire user session family immediately** and return `401 Unauthorized` (force password login).

### ASP.NET Core Implementation Checklist
1. **Package:** `Microsoft.AspNetCore.Authentication.JwtBearer` (matching `TargetFramework`, e.g., `10.x` for `net10.0`).
2. **Strongly typed `JwtOptions` with Fail-Fast validation:**
   - `SectionName = "Jwt"`
   - `[Required] Issuer`, `[Required] Audience`
   - `[Required, MinLength(32)] SigningKey` (256-bit minimum for HS256)
   - `[Range(1, 60)] AccessTokenMinutes = 15`, `[Range(1, 30)] RefreshTokenDays = 7`
   - Bind with `.BindConfiguration(JwtOptions.SectionName).ValidateDataAnnotations().ValidateOnStart()` so startup fails immediately if missing/weak.
   - Store `Jwt:SigningKey` in **User Secrets / environment variables** (never in Git or `appsettings.json`):
     ```bash
     dotnet user-secrets init --project <Presentation.csproj>
     dotnet user-secrets set "Jwt:SigningKey" "<strong-256-bit-key>" --project <Presentation.csproj>
     ```
3. **`JwtTokenGenerator`:**
   - Use short standard claim names (`sub`, `email`, `jti`, `role`, `scope`).
   - Use `DateTime.UtcNow` (never `DateTime.Now`).
   - Hash refresh tokens with `SHA256.HashData` before persisting.
4. **Configure `AddJwtBearer` in `Program.cs`:**
   - `options.MapInboundClaims = false;` — disables legacy WS-Federation renaming so `"sub"` and `"role"` stay exact JSON claim names (not `.../nameidentifier`).
   - `ValidateIssuer = true`, `ValidateAudience = true`, `ValidateIssuerSigningKey = true`, `ValidateLifetime = true`.
   - `ClockSkew = TimeSpan.FromSeconds(30);` (reduces default 5 min).
   - `NameClaimType = "sub"`, `RoleClaimType = "role"`.

---

## 3. Policy-Based Authorization & IDOR / BOLA Protection

### Why `[Authorize]` Alone Is Not Enough (OWASP API1:2023)
`[Authorize]` only checks that the JWT is valid. If Customer A calls `GET /api/v1/orders/{customerBOrderId}` or `POST .../cancellation` and the handler does not verify `order.CustomerId == currentUserId`, Customer A can read or modify Customer B's data. That is **BOLA (Broken Object Level Authorization) / IDOR (Insecure Direct Object Reference)** — #1 on the OWASP API Security Top 10.

### Four Levels of Access Control

| Level | ASP.NET Core Mechanism | Example Rule | Error Code |
| --- | --- | --- | --- |
| **1. Authentication (AuthN)** | `[Authorize]` | Valid signed JWT required | `401` |
| **2. Roles (RBAC)** | `[Authorize(Roles = "Admin,Support")]` | Staff-only admin endpoints | `403` |
| **3. Policies (PBAC / Claims)** | `[Authorize(Policy = "CanRefundPayments")]` | `Admin` OR (`Support` + `scope=payments.refund`) | `403` |
| **4. Resource Ownership (ABAC / Object-Level)** | `ICurrentUserContext` in handler or `IAuthorizationService` | `order.CustomerId == UserId \|\| IsInRole("Admin")` | `403` (or `404` anti-enumeration) |

### `401` vs `403` vs `404` (Anti-Enumeration)
- **`401 Unauthorized`:** Unknown caller (missing header, bad signature, expired token).
- **`403 Forbidden`:** Known caller, lacks required role/scope or is not the resource owner.
- **`404 Not Found` (anti-enumeration):** In high-security systems (banking/medical), return `404` instead of `403` for another user's ID to avoid acting as an *Existence Oracle*. The course defaults to `403` (`ForbiddenAccessException`) for ownership checks.

### Decision Tree for Protected Requests
1. Valid JWT? → **No:** `401 Unauthorized`
2. Passes Policy (role/scope)? → **No:** `403 Forbidden`
3. Resource exists in DB? → **No:** `404 Not Found`
4. `resource.CustomerId == UserId` OR `Admin`? → **No:** `403 Forbidden` (or `404`) → **Yes:** Execute domain logic (`200`/`204`).

### Clean Architecture Identity Flow (`ICurrentUserContext`)
Never add `Microsoft.AspNetCore.Http` or inject `IHttpContextAccessor` into `.Application` (violates `FF-03`). Keep HTTP concerns in `.Presentation`:

1. **Domain — `ForbiddenAccessException`:**
   - Inherits from `DomainException` with `Code = "security.forbidden_access"`.
2. **Application — `ICurrentUserContext` port (zero ASP.NET Core deps):**
   - Properties: `bool IsAuthenticated`, `Guid? UserId`, `string? Email`
   - Methods: `Guid GetRequiredUserId()` (prevents silent `Guid.Empty`), `bool IsInRole(string role)`, `bool HasScope(string scope)`
3. **Presentation — `internal sealed HttpCurrentUserContext : ICurrentUserContext`:**
   - Wraps `IHttpContextAccessor` and reads exact claims `"sub"`, `"email"`, `"role"`, `"scope"` (relies on `MapInboundClaims = false`).
   - `HasScope` supports **both** separate `"scope"` claims and space-separated OAuth2 `"scope": "a b"` format.
   - Register with `AddHttpContextAccessor()` + `AddScoped<ICurrentUserContext, HttpCurrentUserContext>()`.
4. **Application CQRS Handler (anti-IDOR check):**
   ```csharp
   Guid currentUserId = _currentUser.GetRequiredUserId();
   if (order.CustomerId != currentUserId && !_currentUser.IsInRole("Admin"))
       throw new ForbiddenAccessException($"User '{currentUserId}' is not allowed to cancel order '{command.OrderId}'.");
   ```
5. **Prevent Mass Assignment / Over-Posting (OWASP API3:2023):**
   - **Never** accept `CustomerId` / `UserId` from request body, query string, or public `X-User-Id` header.
   - Remove `CustomerId` from request DTOs and always obtain it from `_currentUser.GetRequiredUserId()`. (`X-User-Id` is only safe behind a trusted private API Gateway over mTLS.)

### Named Policies vs Resource-Based Authorization
- **Named policies (`AddAuthorizationBuilder()`):** Centralize policy constants (e.g., `AuthorizationPolicies.CanRefundPayments`, `CanReadPayments`) and compose `RequireAuthenticatedUser()`, `RequireRole(...)`, and `RequireAssertion(...)`. Apply via `[Authorize(Policy = ...)]`.
- **Resource-based (`AuthorizationHandler<TRequirement, TResource>` + `IAuthorizationService`):** Alternative for complex ABAC rules shared across many controllers.
- **Guideline:** Prefer `ICurrentUserContext` inside CQRS handlers for ownership checks (works identically for REST, gRPC, and unit tests). Use `AuthorizationHandler<TRequirement, TResource>` when sharing complex ABAC rules across presentation controllers.

---

## 4. Global Exception Handling (`IExceptionHandler`) & RFC 9457 Problem Details

### Why Not `try-catch` in Controllers?
- Duplicates boilerplate across controllers and produces inconsistent JSON error shapes.
- Unhandled exceptions (`SqlException`, `NullReferenceException`) can leak stack traces, table names, and file paths — **Information Disclosure (CWE-209)**.

### `IExceptionHandler` Chain of Responsibility + `IProblemDetailsService`
Handlers run in **registration order** (`true` stops the chain, `false` passes to the next handler):

1. **`DomainExceptionHandler` (registered first):**
   - Logs at **`LogWarning`** (never `LogError`, so client errors don't page on-call).
   - Maps exceptions to RFC 9457 status codes:

| Exception / Source | HTTP Status | `errorCode` | Log Level |
| --- | --- | --- | --- |
| ModelState / JSON / `InvalidQuantityException` / `InvalidPriceException` | `400 Bad Request` | `validation.contract_violation` / `ex.Code` | `Information` / `Warning` |
| `UnauthorizedAccessException` / missing/bad JWT | `401 Unauthorized` | `security.unauthorized` | `Warning` |
| `ForbiddenAccessException` / failed policy / IDOR | `403 Forbidden` | `security.forbidden_access` | `Warning` |
| `CartNotFoundException` / `OrderNotFoundException` | `404 Not Found` | `*.not_found` | `Warning` |
| `OrderModificationForbiddenException` / `PaidOrderCancellationException` / `Idempotency-Key` conflict | `409 Conflict` | `ex.Code` | `Warning` |
| Other `DomainException` invariants (e.g., `CartValueTooLowException`) | `422 Unprocessable Entity` | `ex.Code` | `Warning` |
| Unhandled technical errors (`SqlException`, etc.) | `500 Internal Server Error` | `server.unexpected_error` | `Error` (**masked in response!**) |

   - Returns `false` for unknown technical exceptions so they fall through to `GlobalExceptionHandler`.
   - Writes via `_problemDetailsService.TryWriteAsync(...)` (not manual `WriteAsJsonAsync`) so global `AddProblemDetails()` customizations and `Content-Type: application/problem+json` apply automatically.

2. **`GlobalExceptionHandler` (safety net, registered last):**
   - Logs the **full exception + stack trace** server-side with `LogError`.
   - Returns HTTP `500` with a **generic masked message**:
     `"Could not process the request. Provide the traceId to support."`
   - **Never** include `exception.Message`, `exception.ToString()`, or `exception.StackTrace` in a 500 JSON response.

3. **Controllers:** ZERO `try-catch` blocks — just call the CQRS handler and return `Ok`/`NoContent`/`CreatedAtAction`.

### Unifying Empty Auth Middleware Responses (`401`/`403`/`404`)
`UseAuthentication()` and `UseAuthorization()` do **not** throw exceptions; they return empty bodies (0 bytes). Combine `AddProblemDetails(...)` with `app.UseStatusCodePages()` so **every** error returns `application/problem+json`:
- `CustomizeProblemDetails` sets:
  - `Instance = context.HttpContext.Request.Path`
  - `Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier`
  - Fallback `errorCode` and `Type` (`https://<host>/errors/{errorCode}`) for `400`/`401`/`403`/`404` when not already set.

### Exact Middleware Order in `Program.cs`
```csharp
app.UseExceptionHandler(); // 1. FIRST — catches exceptions from entire pipeline
app.UseStatusCodePages();  // 2. Converts empty 401/403/404 bodies to Problem Details
app.UseAuthentication();   // 3. Validates JWT signature, issuer, audience, lifetime
app.UseAuthorization();    // 4. Enforces [Authorize] and policies
app.MapControllers();
```

### Sample RFC 9457 Response (`application/problem+json`)
```json
{
  "type": "https://eshop.local/errors/security.forbidden_access",
  "title": "Access denied",
  "status": 403,
  "detail": "User '11111111-...' is not allowed to cancel order '7c9e6679-...'.",
  "instance": "/api/v1/orders/7c9e6679-.../cancellation",
  "errorCode": "security.forbidden_access",
  "traceId": "00-9c4f1a2b3c4d5e6f708192a3b4c5d6e7-1234567890abcdef-01"
}
```

---

## 5. Testing Security & Problem Details in `WebApplicationFactory`

### Anti-Patterns to Reject
- **Disabling auth in Testing** (`if (!app.Environment.IsEnvironment("Testing")) app.UseAuthorization();`) — completely skips security checks.
- **Fake auth handler always returning `Admin`** — hides IDOR/BOLA bugs and never tests expired/forged tokens.
- **Manual-only Scalar UI / Postman checks** — regressions slip back in on the next refactor. Only automated tests in `dotnet test`/CI keep protections permanent.

### Testing Strategy Comparison

| Strategy | How It Works | When to Use |
| --- | --- | --- |
| **Real `JwtBearer` + `TestJwtTokenFactory`** *(Recommended)* | Inject test `Jwt:Issuer`, `Jwt:Audience`, `Jwt:SigningKey` via `ConfigureAppConfiguration` and sign real JWTs | Tests 100% of production pipeline (`MapInboundClaims`, `ClockSkew`, signature, issuer, audience, `exp`) |
| **Custom `TestAuthenticationHandler`** | Override auth scheme in `ConfigureTestServices` to read `X-Test-UserId` / `X-Test-Roles` headers | When production relies on an external cloud OIDC/JWKS IdP unavailable in CI |

### `TestJwtTokenFactory` Helpers
- `CreateToken(userId, email, roles, scopes, notBeforeUtc, expiresUtc, signingKeyOverride)`
- `CreateExpiredToken(userId)` (e.g., `nbf = -15 min`, `exp = -5 min`)
- `CreateTokenWithInvalidSignature(userId)` (signed with a different 32+ char key)

### Five-Point Security Integration Test Matrix
Run against real `WebApplicationFactory<Program>` + SQL container (e.g., Testcontainers `MsSqlContainer`):

1. **Anonymous call (no `Authorization` header):**
   - Expect `401 Unauthorized`, `Content-Type: application/problem+json`, `errorCode = "security.unauthorized"`, non-empty `traceId`.
2. **Expired & forged JWT:**
   - Expect `401 Unauthorized` for both.
3. **Insufficient policy (RBAC + Claims):**
   - `Customer` and `Support` *without* required scope both get `403 Forbidden` on policy-protected endpoints (e.g., refund).
4. **Anti-IDOR / BOLA (two real users: Victim B & Attacker A):**
   - Customer B creates resource → Customer A tries to read/cancel it → expect `403 Forbidden` (`security.forbidden_access`, `application/problem+json`, `traceId`).
   - **Verify DB state:** Customer B re-reads the resource and confirms `200 OK` and unchanged state.
5. **`422` domain contract & `500` masking (CWE-209):**
   - Domain invariant failure → `422 Unprocessable Entity`, `application/problem+json`, expected `type` and `errorCode`, non-empty `traceId`.
   - Forced unhandled exception (via `factory.WithWebHostBuilder(...)` + throwing fake repo) → `500 Internal Server Error`, `application/problem+json`, `errorCode = "server.unexpected_error"`, non-empty `traceId`, and response body must **NOT** contain connection strings, `"StackTrace"`, or internal stack frames (`"at EShop."`).

### Running Security Tests
```bash
dotnet test <IntegrationTests.csproj> --filter "FullyQualifiedName~Security" --logger "console;verbosity=normal"
```

---

## 6. Standards & References
- [IETF RFC 7519 — JSON Web Token (JWT)](https://www.rfc-editor.org/rfc/rfc7519)
- [IETF RFC 9700 — OAuth 2.0 Security Best Current Practice](https://www.rfc-editor.org/rfc/rfc9700)
- [IETF RFC 9457 — Problem Details for HTTP APIs](https://www.rfc-editor.org/rfc/rfc9457)
- [OWASP API1:2023 — Broken Object Level Authorization (BOLA)](https://owasp.org/API-Security/editions/2023/en/0xa1-broken-object-level-authorization/)
- [OWASP API2:2023 — Broken Authentication](https://owasp.org/API-Security/editions/2023/en/0xa2-broken-authentication/)
- [OWASP API3:2023 — Broken Object Property Level Authorization](https://owasp.org/API-Security/editions/2023/en/0xa3-broken-object-property-level-authorization/)
- [OWASP Error Handling Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Error_Handling_Cheat_Sheet.html)
- [OWASP WSTG — Testing for IDOR](https://owasp.org/www-project-web-security-testing-guide/latest/4-Web_Application_Security_Testing/05-Authorization_Testing/04-Testing_for_Insecure_Direct_Object_References)
- [Microsoft Learn — Configure JWT bearer authentication](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication)
- [Microsoft Learn — Introduction to authorization](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/introduction)
- [Microsoft Learn — Handle errors in ASP.NET Core (`IExceptionHandler` & `ProblemDetails`)](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling)
- [Microsoft Learn — Integration tests (Mock authentication)](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests#mock-authentication)

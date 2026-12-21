# AI Execution Plan — Spec-Driven Development Lab (Complete)

You are acting as an engineering AI coding agent executing this assignment in **Spec-Anchored SDD** mode. Follow every gate strictly. Do not invent domain names outside the specs, and verify every step with the stack's build and test commands.

## Global Agent Rules
- Treat `AGENTS.md`, `.github/copilot-instructions.md`, and `docs/architecture/*.md` as the single source of truth.
- Enforce strict Clean Architecture (4 layers), CQRS separation (tracked writes vs. no-tracking/read-only reads), zero `public` setters on Domain entities/aggregates/VOs, zero ORM/persistence packages in `Domain`, non-public `Infrastructure/Acl` implementations, zero foreign `*_DTO` leaks into `Domain`/`Application`, and locale-independent parsing/formatting.
- Never write mock-tautology tests or assertion-free smoke tests.
- Stop at every **STOP / APPROVAL GATE**.

---

## Stage 1: Equip Repository with Steering Files & Audit `.md` Specs (15 min)
1. Verify existence of `docs/architecture/aggregates-and-invariants.md`, `docs/architecture/stateDiagram-*.md`, and `docs/architecture/context-map.md`.
2. Audit all three files and report:
   - Missing/ambiguous aggregate, VO, strongly-typed ID, or exception names, invariants, Given-When-Then cases, and state transitions.
   - ACL mapping completeness: ≥ 3 foreign elements, ≥ 1 Value Object mapping, and ≥ 1 `DomainException` mapping.
   - Required edits to update those `.md` files if incomplete.
3. Create/update **both** root `AGENTS.md` and companion `.github/copilot-instructions.md` tailored to the project names and tech stack, explicitly covering:
   - Map of `docs/architecture/*.md` files as single source of truth.
   - Mandatory build & test commands and the `Plan -> Red -> Green` loop.
   - 4 Clean Architecture layer rules & CQRS split (tracked writes vs. `.AsNoTracking()` / `readOnly = true` reads).
   - Ban on `public` setters and ORM/database libraries in `Domain`.
   - `Infrastructure/Acl` internal/non-public rules and unit testing conventions.
4. **STOP / APPROVAL GATE:** Wait for user approval before Stage 2.

---

## Stage 2: Automated Architecture Guards (20 min)
1. Ensure the stack's architecture testing library is installed in the test project (`NetArchTest.Rules` / `ArchUnit` / `ts-arch` / `dependency-cruiser` / `pytest-archon` / `import-linter` / `go-arch-lint` / `Deptrac` / `PHPArkitect`).
2. Implement **at least 5 automated architecture tests**:
   - `Domain` has no dependency on `Application`, `Infrastructure`, `Presentation`, or ORM/database libraries (EF Core, JPA/Hibernate, TypeORM, SQLAlchemy, etc.).
   - No `public` setters (`public set`, `@Setter`, mutable equivalents) on `Domain` entities, aggregates, or Value Objects.
   - All exceptions in `Domain/Exceptions` inherit from `DomainException`.
   - Repositories, `DbContext`, and `Infrastructure/Acl` classes are hidden from external access (using stack-idiomatic visibility + test exposure such as `InternalsVisibleTo` where needed).
   - No foreign `*_DTO` types leak into `Domain` or `Application`.
3. Run the architecture tests and output **only** violations first.
4. Fix only those violations while keeping documented contracts intact, then re-run until all 5+ tests are GREEN.
5. **STOP / APPROVAL GATE:** Confirm all architecture tests pass before Stage 3.

---

## Stage 3: CQRS CRUD + Database Persistence + REST Controller (30 min)
Always treat `#file:AGENTS.md`, `#file:docs/architecture/aggregates-and-invariants.md`, and `#file:docs/architecture/stateDiagram-*.md` as active context for the selected Bounded Context / aggregate.

### 3.1 Contracts & File Plan
- List files to create/update in `Domain`, `Application`, `Infrastructure`, and `Presentation`.
- Define base CQRS contracts (`ICommand<TResponse>`, `ICommandHandler<TCommand, TResponse>`, `IQuery<TResponse>`, `IQueryHandler<TQuery, TResponse>`, or stack equivalent) and CRUD/operation signatures.
- **STOP / APPROVAL GATE:** Wait for approval before implementing handlers or controllers.

### 3.2 Write Path & Persistence
- `Create*` Command + Handler: builds Value Objects and Aggregate Root per `aggregates-and-invariants.md`, persists via repository.
- `<DomainOperation>*` Command + Handler: loads aggregate with change tracking and required child collections, invokes state-transition method per `stateDiagram-*.md` (enforcing invariants / throwing `DomainException`), commits via `SaveChangesAsync()` (or equivalent).
- `Delete*` Command + Handler: verifies domain precondition and deletes aggregate via repository.
- `Infrastructure`: repository + ORM configuration persisting full aggregate state including Value Objects (MSSQL / InMemory / stack DB equivalent), zero ORM references in `Domain`.

### 3.3 Read Path & Presentation
- `Get*ById` and `GetAll*` Queries + Handlers: read without change tracking (`.AsNoTracking()` / `readOnly = true`), return flat `*Dto` objects.
- `Presentation`: REST controller exposing `POST` (Create), `GET` and `GET /{id}` (Read), `PUT` or `POST /{id}/...` (Update via domain command), and `DELETE` (Delete), delegating directly to CQRS handlers.
- Build and run tests; report any persistence or mapping issues.

---

## Stage 4: ACL in `Plan -> Red -> Green` Loop (25 min)
### 4.1 Plan & Port Contract
- Propose port interface in `Application/Ports` (domain types only; zero `*_DTO`) and `DomainException` types per `context-map.md`.
- **STOP / APPROVAL GATE:** Wait for approval before creating ACL code.

### 4.2 RED Phase
- Add internal/non-public external `*_DTO` types and a `*Translator` skeleton throwing `NotImplementedException` (or equivalent).
- Write **≥ 5 unit tests** against real SUT instances covering `context-map.md` (≥ 3 foreign elements, ≥ 1 VO, ≥ 1 `DomainException`, locale-independent parsing/formatting; no mock tautologies).
- Run tests and confirm RED failures.

### 4.3 GREEN Phase
- Implement internal `*Translator`, `*Adapter` (transport/timeout error handling), and `*Acl` facade in `Infrastructure/Acl`, wire DI, and verify all unit + architecture tests are GREEN.

---

## Final Audit, DoD Check & Live Mutation Script
1. Verify DoD:
   - Root `AGENTS.md`, `.github/copilot-instructions.md`, and updated `docs/architecture/*.md` present.
   - ≥ 5 architecture guards GREEN.
   - Full CQRS CRUD + DB persistence + REST controller working.
   - ACL port, internal translator/adapter/facade, ≥ 3 mapped elements (≥ 1 VO, ≥ 1 `DomainException`), and ≥ 5 translator unit tests GREEN.
   - Repo ready for submission with green unit + architecture test screenshot.
2. Audit `git diff` for mock tautologies, missing assertions, and boundary leaks.
3. Provide exact 2-step **live mutation & revert commands** (setter/visibility break -> architecture test fails; translator branch commented out -> unit test fails).
# ADR 0002: Use CQRS Features in Task Management

- **Status:** Accepted
- **Decision date:** 2026-12-05

## Context

Task Management currently combines create, publish, and explore operations in `TaskApplicationService`, while the repository already separates persistence from the domain. The project guidance calls for CQRS command/query features and controllers that delegate to application handlers.

## Decision

Represent create and publish as commands and task exploration as a query. Keep each contract and handler under `.Application/Features/`; retain repository interfaces in the Application layer. Preserve established HTTP behavior during this internal refactoring unless an OpenAPI contract explicitly versions a route change.

## Consequences

- Commands and queries can evolve and be tested independently.
- Application handlers remain independent of ASP.NET Core and EF Core.
- The existing service abstraction and its tests are replaced by focused handler tests.

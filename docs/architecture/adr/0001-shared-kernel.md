# ADR 0001: Introduce a Small Shared Kernel

- **Status:** Accepted
- **Decision date:** 2026-12-05

## Context

The Context Map identifies `Money`, `Currency`, and `Description` as shared value objects, but the solution had no Shared Kernel project. Keeping common concepts in one context would force another context to depend on that context's domain layer; duplicating them would permit inconsistent semantics.

## Decision

Create `src/SharedKernel/UniTask.SharedKernel/` as a dependency-free project containing only immutable `Money`, `Currency`, and `Description` value objects. Contexts may reference this project, but the Shared Kernel may not reference contexts. Context-specific value objects, including `TaskCost`, remain in their owning context.

## Consequences

- Shared semantics have a single implementation and are covered by focused value-object tests.
- Changes to these types require coordination across their consumers.
- The project must stay deliberately small; domain entities, persistence, API contracts, and integrations do not belong there.

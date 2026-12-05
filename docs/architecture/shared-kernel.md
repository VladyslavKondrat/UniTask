# Shared Kernel

The Shared Kernel is the sole source project permitted to be referenced by multiple bounded contexts. It contains only immutable, context-neutral value objects with stable semantics.

## Initial public value objects

- `Currency`: normalized three-letter uppercase currency code in ISO 4217 form.
- `Money`: non-negative decimal amount paired with a `Currency`; equality includes both fields.
- `Description`: trimmed, non-empty descriptive text.

Do not add entities, aggregates, business workflows, persistence mappings, API DTOs, or third-party package dependencies. Context-specific constraints remain in their bounded context. For example, Task Management's `TaskCost` continues to enforce its own minimum and maximum even when represented using shared monetary values.

## Dependency rule

Domain projects may reference `UniTask.SharedKernel`. The Shared Kernel must not reference any bounded context or infrastructure project. Cross-context references to another context's Domain, Application, or Infrastructure remain prohibited.

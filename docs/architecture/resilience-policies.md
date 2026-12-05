# Resilience Policies

Resilience is configured per downstream integration, not applied as a blanket policy to every request. No concrete ERP, Stripe, or OIDC adapter is currently implemented, so this document defines required policy behavior without inventing endpoint-specific time budgets.

## Pipeline order

When an integration is added, compose its Polly v8 strategies in this outer-to-inner order:

1. **Fallback or failure mapping** for an exhausted timeout or open circuit. Use only a business-approved fallback; otherwise return a dependency failure (`503` or `504`) with `Retry-After` where applicable.
2. **Total request timeout**, which must exceed the aggregate budget of all attempts and backoff delays.
3. **Retry** with exponential backoff and jitter, only for transient failures (`408`, `429`, `503`, `504`, or network failures). Retry only idempotent operations, or POST requests protected by a persisted idempotency key. Never retry `400`, `401`, `403`, `404`, `409`, or `422`.
4. **Circuit breaker and concurrency isolation**, scoped to the downstream dependency and configured from measured service behavior.
5. **Attempt timeout**, shorter than the total timeout so a failed attempt can be retried within the request budget.

## Per-integration requirements

Before enabling a pipeline, record the endpoint, idempotency semantics, retryable failures, total and attempt budgets, circuit-breaker thresholds, bulkhead limits, and fallback behavior in the owning ADR or integration specification. Avoid default `HttpClient` timeouts; use `IHttpClientFactory` and the owning context's service-discovery configuration.

## Tests

Each resilient adapter must use deterministic fault-injection tests with a scripted `HttpMessageHandler`. Verify attempt counts, idempotency-key preservation, no retries for non-transient client errors, timeout behavior, and fast failure while the circuit is open. Do not rely on real network calls or wall-clock sleeps in unit tests.

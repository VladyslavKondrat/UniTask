# Resilience Policies

Resilience is configured per downstream integration, not applied as a blanket policy to every request. No concrete ERP, Stripe, or OIDC adapter is currently implemented. The diagrams below specify a proposed, testable baseline for the Application & Fulfillment escrow call; they do not claim that its adapter, HTTP route, or policy is already deployed.

The target API catalog in [rest-and-error-catalog.md](./rest-and-error-catalog.md) names the incoming command `POST /api/v1/applications/{id}/escrow-holds` and the outgoing domain port `IUniversityBillingPort.HoldEscrowAsync`. The port communicates with the University Billing ERP through the `SoapErpAdapter` SOAP `HoldFunds` operation. The ERP's actual network URL/path is not specified in the architecture documents; do not infer one from the UniTask API route.

## Main synchronous call: five-layer pipeline

```mermaid
flowchart TD
    caller["Caller"]
    endpoint["ApplicationFulfillment<br/>target API route: POST /api/v1/applications/{id}/escrow-holds"]
    key["Persist and pass Idempotency-Key K<br/>same K for every retry of this POST"]
    fallback["1. Fallback / failure mapping<br/>Only after exhaustion or open circuit; return dependency failure, never fake success"]
    total["2. TotalRequestTimeout<br/>12 s"]
    retry["3. Retry + exponential backoff and jitter<br/>3 retries (4 attempts total); delays: 250 ms, 500 ms, 1,000 ms"]
    breaker["4. Circuit Breaker + Bulkhead<br/>FailureRatio 0.5; MinimumThroughput 4 / 10 s; BreakDuration 30 s<br/>Bulkhead: 20 concurrent calls, queue 0"]
    attempt["5. AttemptTimeout<br/>2 s per attempt"]
    port["Outgoing Port: IUniversityBillingPort<br/>HoldEscrowAsync(applicationId, requesterId, totalPrice)"]
    adapter["ApplicationFulfillment Infrastructure<br/>SoapErpAdapter"]
    erp["University Billing ERP<br/>SOAP operation: HoldFunds<br/>(network endpoint URL/path not specified)"]
    retryRules["Retry ShouldHandle: HTTP 502, 503, 504, 408, 429 and timeout<br/>Do not retry: HTTP/errorCode 400, 404, 422<br/>Also exclude 401, 403, 409 and all other non-transient errors"]
    budget["12 s > (3 retries + 1) × 2 s + (0.25 + 0.5 + 1) s<br/>12 s > 9.75 s"]

    caller --> endpoint --> key --> fallback --> total --> retry --> breaker --> attempt --> port --> adapter --> erp
    retry -. policy .-> retryRules
    total -. timeout budget .-> budget
```

The `Idempotency-Key` must be durably associated with the incoming command before dispatching the POST through the retry strategy, and the same key must be preserved on every attempt. Backoff values are upper-bound delays including jitter for this budget example. Configure and validate production values against measured ERP latency and the owning integration's service objectives.

## Target service stops answering

```mermaid
sequenceDiagram
    actor Caller
    participant AF as ApplicationFulfillment
    participant Port as IUniversityBillingPort
    participant Retry as Retry + jitter (3 retries)
    participant CB as Circuit Breaker
    participant Fallback as Fallback
    participant ERP as University Billing ERP (SOAP HoldFunds)

    Caller->>AF: POST /api/v1/applications/{id}/escrow-holds, Idempotency-Key K
    AF->>AF: Persist K with request before dispatch
    AF->>Port: HoldEscrowAsync(...)
    Port->>Retry: Invoke with K

    loop Up to 4 attempts with the same Idempotency-Key K
        Retry->>CB: Attempt (2 s timeout; bulkhead permit)
        CB->>ERP: SOAP HoldFunds, key K
        ERP--xCB: No response / timeout
        CB->>CB: Record transient failure
        CB-->>Retry: Timeout; retry with backoff + jitter
    end

    Note over CB: In the 10 s sampling window, 4 failures meet MinimumThroughput=4 and FailureRatio=0.5; transition Closed -> Open.
    Retry-->>Fallback: Retries exhausted / circuit open
    Fallback-->>AF: Dependency failure (503; Retry-After where applicable)
    AF-->>Caller: 503 Service Unavailable

    rect rgb(245, 245, 245)
        Note over Caller,ERP: Next call while Open; the caller uses its key for this new logical request.
        Caller->>AF: New POST with Idempotency-Key K2
        AF->>Port: HoldEscrowAsync(...)
        Port->>CB: Attempt
        CB--xPort: Reject in 0 ms with BrokenCircuitException
        Port->>Fallback: Handle BrokenCircuitException
        Fallback-->>AF: Dependency failure (503; Retry-After where applicable)
        AF-->>Caller: 503 Service Unavailable
    end

    Note over CB: After BreakDuration=30 s, allow a probe in Half-Open.
    Port->>CB: Probe call
    alt Probe succeeds
        CB->>CB: Half-Open -> Closed
    else Probe fails
        CB->>CB: Half-Open -> Open; restart BreakDuration
    end
```

Use deterministic chaos/fault-injection tests (for example, a scripted `HttpMessageHandler` or SOAP transport test double) to inject dropped responses, timeouts, and recovery. Assert the retry limit and identical key on each attempt, circuit opening only after the configured throughput/ratio threshold, immediate open-circuit rejection and fallback, and both Half-Open outcomes. Tests must not depend on real network calls or wall-clock sleeps.

## Per-integration requirements

Before enabling a pipeline, record the endpoint, idempotency semantics, retryable failures, total and attempt budgets, circuit-breaker thresholds, bulkhead limits, and fallback behavior in the owning ADR or integration specification. Avoid default `HttpClient` timeouts; use `IHttpClientFactory` and the owning context's service-discovery configuration.

## Tests

Each resilient adapter must use deterministic fault-injection tests. Verify attempt counts, idempotency-key preservation, no retries for non-transient client errors, timeout behavior, and fast failure while the circuit is open. Do not rely on real network calls or wall-clock sleeps in unit tests.

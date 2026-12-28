# Request policies

These packages are part of the 2.7.0 candidate. Use a matching local feed. To check protected reads, populate a cache, revoke access and repeat the request. Verify denial before returning any cached response or replaying a receipt. See the [revocation test](../tests/AstraFlow.Authorization.Tests/AuthorizationTests.cs).

Three independent integrations target .NET 8, 9 and 10. Each uses AstraFlow.Contracts and Microsoft.Extensions.DependencyInjection.Abstractions. Register your mediator and handlers as usual. Install only the policies you need.

## Authorization and context

`AstraFlow.Authorization` adds access checks for selected requests. Define your own immutable context and create a fresh dependency injection scope per API request or worker operation.

```csharp
using AstraFlow.Authorization;
using Microsoft.Extensions.DependencyInjection;

services.AddAstraFlowRequestContext(sp => sp.GetRequiredService<ICallerAccessor>().Current);
services.AddAstraFlowAuthorization<GetReport, Report>((sp, query, token) =>
    sp.GetRequiredService<IAccess>().CanReadAsync(query.ReportId, token));
services.AddAstraFlowAuthorization<ArchiveReport>((sp, command, token) =>
    sp.GetRequiredService<IAccess>().CanArchiveAsync(command.ReportId, token));
services.AddAstraFlowStreamAuthorization<Export, Row>(
    (sp, query, token) => sp.GetRequiredService<IAccess>().CanExportAsync(query, token),
    (sp, query, row, token) => sp.GetRequiredService<IAccess>().CanSeeAsync(row, token));
```

Here `ICallerAccessor.Current` provides a trusted `Caller` value. Inject `RequestContext<Caller>` and read `Value` in an access service or handler. Nested sends in that scope share the value. The context does not flow into another scope or process.

Each access callback returns `ValueTask<bool>`. A false result throws `UnauthorizedAccessException` with a generic message. Host error middleware or existing exception handlers decide how to present it. Only registered request types have a gate. Register the gate before caching, receipt replay and other behaviors that might return a protected response. The mediator resolves handlers and runs request pre-processors before behaviors, so keep constructors and pre-processors free of protected reads and writes.

The first registered behavior runs outermost. If the cache or receipt store runs first, it can return a previous response without ever invoking the gate. Register authorization first for each protected request and test a second call after revoking access, using the same cache or receipt key.

When you register a response gate, AstraFlow checks for earlier built-in cache and idempotency registrations for that exact request and response pair. It emits a `System.Diagnostics.Trace.TraceWarning` for each match with the registration method and zero-based service index. To see these warnings outside a debugger, configure a trace listener before registering services. The check preserves registration order and does not inspect custom behaviors, later service collection edits or container overrides.

Stream authorization runs before the first read on every enumeration. A false item filter skips that item after the source has produced it. Enforce tenant and permission constraints in the underlying query too. Keep the scope alive until enumeration finishes.

## Response caching

`AstraFlow.Caching` provides a bounded, process-local cache per registered request and response pair. Select a partition from trusted context and include every varying input in the item key.

```csharp
using AstraFlow.Caching;

services.AddAstraFlowResponseCache<GetReport, Report>(
    (sp, query) => new ResponseCacheKey(
        sp.GetRequiredService<RequestContext<Caller>>().Value.VisibilityPartition,
        query.ReportId),
    lifetime: TimeSpan.FromMinutes(2),
    capacity: 500,
    shouldStore: report => report.CanCache);
```

This example also uses the optional context above. The key selector can use any application service. Return null to bypass caching. Use an unambiguous partition that includes the tenant, principal and permission version where applicable. Configure a success predicate for result wrappers. A hit shares the response object, so cache immutable values only.

The cache skips null responses, exceptions from the inner pipeline and fills where cancellation is observed before insertion. It stores accepted responses before outer behaviors finish and before mediator post-processors run. If a post-processor fails, the caller can see an exception even though the response is already cached. Post-processors also run on cache hits. Put checks that must succeed before insertion inside the cached pipeline.

Inject `IResponseCache<GetReport, Report>` and call `Invalidate(key)`, `InvalidatePartition(partition)` or `Clear()` after a committed write. Invalidation prevents older pending fills for this request type from storing stale values, including unrelated concurrent misses. Existing unrelated entries stay available. Concurrent misses may execute more than once. The cache uses fixed expiry from insertion and evicts an oldest entry at capacity. For multi-node deployments, coordinate invalidation across nodes or use a host-owned distributed cache.

## Deadlines, retries and failures

`AstraFlow.Resilience` applies an explicit policy at the sender boundary. The mediator's next-stage delegates capture the original cancellation token. Starting at the sender allows a linked token to reach processors, behaviors and handlers.

```csharp
using AstraFlow.Resilience;

var report = await sender.SendWithPolicyAsync(new GetReport(reportId),
    new RequestPolicy
    {
        Timeout = TimeSpan.FromSeconds(3),
        MaxAttempts = 2,
        RetryDelay = TimeSpan.FromMilliseconds(100),
        ShouldRetry = exception => exception is TransientReadException
    },
    cancellationToken);
```

The default sends once. The deadline covers every attempt and delay. Caller cancellation propagates. A deadline-triggered cancellation becomes `TimeoutException`. Cancellation is cooperative. A handler that ignores the token can run past the deadline and return a value. The policy never abandons running work or starts an overlapping retry.

Every retry repeats the entire send with the same request and scope. Retry only operations safe to repeat. Account for stateful dependencies, pre-processors, post-processors and commit ambiguity. Avoid stacking retries with another retry owner. Cancellation exceptions bypass retries. The optional response callback `onFailure` receives the final exception and a state object. Call `state.SetHandled(fallback)` for an explicitly accepted failure. Other exceptions propagate. Existing mediator exception handlers run first.

## Write boundaries

```csharp
services.AddAstraFlowTransaction<SaveReport, SaveResult>(
    (sp, command, token) => sp.GetRequiredService<IUnitOfWork>().BeginAsync(token),
    shouldCommit: result => result.IsSuccess);
```

The host supplies an `IRequestTransaction` sharing the handler's unit of work. Its `DisposeAsync` must roll back uncommitted work and release resources. A rejected result, exception or observed cancellation skips commit. Normal mediator post-processors execute outside this transaction. Define nesting and uncertain commit recovery in the provider adapter.

For replay, implement and register `IIdempotencyStore<SaveReport, SaveResult>`, then register `services.AddAstraFlowIdempotency<SaveReport, SaveResult>()`. The store owns uniqueness, payload fingerprints, concurrency, expiry, replay and atomic persistence of the receipt with the write. Invoke the supplied delegate once for a new operation or return a matching committed response. Reject conflicting reuse. No payloads or receipts are stored by the package. When the store owns the transaction, omit a second transaction behavior unless both explicitly join the same unit of work. Reauthorize every replay.

If the receipt store joins the handler's transaction, register authorization first, then the transaction and finally idempotency. A denied attempt stops before opening the transaction. A failed attempt must roll back both the change and the receipt. An eligible retry through `SendWithPolicyAsync` runs authorization again and opens a fresh transaction in the same scope. A matching replay returns the stored response without invoking the handler. Test revocation between attempts and before replay.

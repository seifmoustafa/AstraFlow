# Native messaging 2.7.0 verification

The comparison uses [MassTransit v8.5.13](https://github.com/MassTransit/MassTransit/tree/v8.5.13/src) at 42e2867. The NuGet commit 74a143b differs in workflow files. See the [dependency audit](native-dependencies.md). The previous AstraFlow candidate had typed contracts, a fixed in-memory consumer list, an external publisher adapter and a relational inbox and outbox. This candidate replaces the adapter with native delivery. No wire compatibility with the reference envelope is assumed.

| Reference capability | AstraFlow implementation | Difference and work for broader parity | Evidence |
|---|---|---|---|
| [Send][mt-SendEndpoint] and [publish][mt-PublishEndpoint] endpoints | Bus sends to one local handler, consumes in registration order and publishes through one configured publisher | No endpoint address resolver. Bind one Transport per destination. | BusTests, BrokerChecks |
| [Receive pipeline][mt-ReceivePipeDispatcher], [consumer scopes][mt-ScopeConsumerFactory] and [concurrency limits][mt-ConcurrencyLimitFilter] | Scoped consumer attempts, ordered middleware, concurrency limits, draining | The host owns startup and drain order. Without a [hosted service][mt-MassTransitHostedService], stop intake before disposing scopes. | BusTests, NativeCheckout |
| [JSON envelopes][mt-SystemTextJsonMessageSerializer] and headers | Messaging contracts, immutable metadata, bounded JSON transport, IDs and trace propagation | Use an explicit contract name across deployments. Register derived types with System.Text.Json. Legacy envelopes may require converters. | TransportTests, BrokerChecks |
| [RabbitMQ topology][mt-RabbitMqConsumeTopology] and [settlement][mt-RabbitMqReceiveLockContext] | Direct, topic and fanout exchanges, optional quorum queues, mandatory persistent publishes with confirms, manual settlement and recovery | The three-node Docker probe checks confirmed backlog with fresh clients and endpoint switching with a live producer and consumer configured with a host resolver. The majority-loss probe checks an unconfirmed write with one node running, a same-ID retry after quorum returns and one durable workflow transition per order. Cross-host network partitions remain unverified. | BrokerChecks, Recovery, QuorumProbe |
| [Retries][mt-RetryFilter], [delayed redelivery][mt-RedeliveryRetryFilter] and [fault routing][mt-GenerateFaultFilter] | Delivery classifies failures. Transport retries locally and confirms quarantine before acknowledging poison messages. Shutdown leaves unsettled deliveries for redelivery. | Avoid multiplying retry budgets across layers. Deferred retries require explicit scheduling. No automatic fault event contract. | BusTests, BrokerChecks |
| [Scheduling and cancellation][mt-MessageScheduler] | Scheduling uses persisted due times and claims | Host polls due work. Recurring calendars and broker plugins are outside one-shot scheduling. | WorkflowTests |
| [Saga correlation and persistence][mt-SagaRepository] | Workflows commits correlated versioned state, receipts and outgoing work together | No saga DSL or compensation engine. Application owns compensation and authorization of correlation keys. | WorkflowTests, NativeCheckout |
| [EF inbox and outbox][mt-EntityFrameworkOutboxContextFactory] | Outbox supports leases, stale-owner rejection and replay. EF integration supports transactional receipts. | At-least-once delivery. Consumers must make external effects idempotent. File snapshots suit bounded single-host workloads. Measure contention and retention before scaling. | WorkflowTests, Recovery |
| [Health checks][mt-BusHealthCheck] and [instrumentation][mt-InstrumentationOptions] | Messaging.Diagnostics emits spans, operation counts, durations, retries and routed failures. Bus health tracks admission and drain. Transport reports readiness. | The host chooses exporters, logging and health endpoints. A running bus alone cannot prove broker connectivity. | [BusTests](../../tests/AstraFlow.Bus.Tests/BusTests.cs), [BrokerChecks](../../examples/Messaging/BrokerChecks.cs) |
| [Test harness][mt-BusTestHarness] | Messaging.Testing captures delivery evidence without payloads | Use real broker probes for persistence, topology and restarts. | ProbeTests, NativeCheckout |
| [Custom transports][mt-ISendTransport] and other riders | Implement IMessagePublisher and IMessageConsumer for host integrations | Only RabbitMQ has a native network adapter. Other providers require independent protocol and recovery suites. | InMemoryMessageBus, BrokerChecks |
| [Request clients][mt-RequestClient], [routing slips][mt-RoutingSlipBuilder], [jobs][mt-JobConsumerMessageFilter] and [batches][mt-BatchConsumer] | No general implementation | Separate design needed for deadlines, cancellation, compensation, persistence and backpressure. A local send has no remote response guarantee. | Open |

[mt-SendEndpoint]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Transports/SendEndpoint.cs
[mt-PublishEndpoint]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit.Abstractions/Transports/PublishEndpoint.cs
[mt-ReceivePipeDispatcher]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Transports/ReceivePipeDispatcher.cs
[mt-ScopeConsumerFactory]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/DependencyInjection/DependencyInjection/ScopeConsumerFactory.cs
[mt-ConcurrencyLimitFilter]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Middleware/ConcurrencyLimitFilter.cs
[mt-SystemTextJsonMessageSerializer]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Serialization/SystemTextJsonMessageSerializer.cs
[mt-RabbitMqConsumeTopology]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/Transports/MassTransit.RabbitMqTransport/RabbitMqTransport/Topology/RabbitMqConsumeTopology.cs
[mt-RabbitMqReceiveLockContext]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/Transports/MassTransit.RabbitMqTransport/RabbitMqTransport/RabbitMqReceiveLockContext.cs
[mt-RetryFilter]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Middleware/RetryFilter.cs
[mt-RedeliveryRetryFilter]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Middleware/RedeliveryRetryFilter.cs
[mt-GenerateFaultFilter]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Middleware/GenerateFaultFilter.cs
[mt-MessageScheduler]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Scheduling/MessageScheduler.cs
[mt-SagaRepository]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Sagas/Saga/SagaRepository.cs
[mt-EntityFrameworkOutboxContextFactory]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/Persistence/MassTransit.EntityFrameworkCoreIntegration/EntityFrameworkCoreIntegration/EntityFrameworkOutboxContextFactory.cs
[mt-BusHealthCheck]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Monitoring/BusHealthCheck.cs
[mt-InstrumentationOptions]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Monitoring/InstrumentationOptions.cs
[mt-BusTestHarness]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Testing/BusTestHarness.cs
[mt-ISendTransport]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit.Abstractions/Transports/ISendTransport.cs
[mt-RequestClient]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Clients/RequestClient.cs
[mt-RoutingSlipBuilder]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/RoutingSlipBuilder.cs
[mt-JobConsumerMessageFilter]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Middleware/JobConsumerMessageFilter.cs
[mt-BatchConsumer]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/Consumers/Batching/BatchConsumer.cs
[mt-MassTransitHostedService]: https://github.com/MassTransit/MassTransit/blob/42e28676e3037acdf496b36b35b959bfe6318802/src/MassTransit/MassTransitHostedService.cs

## Reproduction and limits

Run `bash scripts/verify-rabbitmq-docker.sh` on a Docker host or use `scripts/verify-rabbitmq.ps1` with local Windows broker and Erlang distributions. Use a disposable broker. The Windows run verified two subscribers, concurrency, poison preservation, cancellation, return of unsettled work, reconnection after broker restart, lease recovery and one durable effect across duplicates. The live broker probe also deletes its unique receive queue, requires readiness to clear and verifies a fresh delivery after explicit restart. The checkout example combines all nine packages. It sends the purchase through RabbitMQ, retries a transient handler failure, commits a workflow transition and stages one receipt. The restart scenario stops the broker before receipt dispatch. The launcher waits for the offline publish to fail and the store to reopen. Once the broker restarts and the lease expires, the scheduler republishes the pending receipt. A separate connection validates the receipt ID, order number, 255-byte correlation ID and 1,024-byte `boundary` header value. Both metadata values end in a four-byte UTF-8 character. A second dispatch must find no pending work.

Run `CHECKOUT_MATRIX=true bash scripts/verify-rabbitmq-docker.sh` with .NET 8, 9 and 10 installed to repeat the [broker job](https://github.com/seifmoustafa/AstraFlow/actions/runs/52402302192/job/162093557165) at `10163e8`. All three runtimes confirmed receipt on a separate connection. The restart scenario ran on .NET 10 and confirmed receipt again after recovery. The [three-node quorum job](https://github.com/seifmoustafa/AstraFlow/actions/runs/52402302192/job/162093557622) ran separately.

Two additional isolated .NET hosts loaded the Venue court lookup and Portfolio published-site lookup handlers with packed 2.7.0 libraries. Each exercised separate producer and consumer connections, two successful reads, a SQLite failure, one retry and three DI scopes. A second run hosted both handlers concurrently in separate Kestrel processes. Each returned 200 for an existing record and 404 for an absent one before shutdown of the disposable broker. Each HTTP endpoint returned 503 when its transport readiness check failed. After broker recovery each returned 200 and 404 again without restarting either host. Each process observed one SQLite failure, one retry, five distinct scopes and no in-flight work after drain. These private fixtures exercise real handlers in test hosts. They do not cover complete production startup, network partitions or independent developer feedback.

Run `dotnet run -c Release --project benchmarks/NativeMessaging`. One local run used a single no-op consumer, a fixed small envelope, 10,000 warmups and seven rounds of 50,000 operations. Medians include process allocations. Other builds were active.

| Operation | ns/op | B/op |
|---|---:|---:|
| Existing in-memory test publisher with ID recording | 790 | 216 |
| Scoped consumption | 1,628 | 888 |
| Scoped send | 857 | 880 |
| JSON envelope round trip | 5,360 | 1,496 |

The scoped paths include DI lifecycle and instrumentation. These figures do not measure RabbitMQ throughput or support a speedup claim. Run isolated, randomized trials with representative payloads and tail latency before setting performance budgets.

## Metadata construction

The same benchmark also constructs metadata with a 32-character correlation ID and prebuilt dictionaries. It reports median time and current-thread allocations over seven rounds of 40,000 calls after 10,000 warmups. A Windows .NET 10.0.16 Release run with direct character scans measured 154 ns for the ID alone, 427 ns for two ASCII headers, 301 ns for a Unicode header and 484 ns for a 1,024-byte ASCII value.

A separate local comparison compiled the constructor from `676f590`, the strict UTF-8 validation at `10163e8` and the direct scans together under distinct namespaces. It rotated all six execution orders, warmed up for six rounds and measured 36 rounds with default tiering. Each round used 40,000 constructions per variant, reduced to 4,000 for the longest value.

| Input | 676f590 ns/op | 10163e8 ns/op | Direct scans ns/op | Median paired change vs 10163e8 |
|---|---:|---:|---:|---:|
| Correlation only | 112 | 104 | 55 | −48% |
| Two ASCII headers | 311 | 281 | 189 | −33% |
| Unicode header | 220 | 201 | 130 | −35% |
| 1,024-byte value | 3,662 | 3,431 | 1,103 | −67% |

With default tiering, correlation-only allocations fell from 192 to 160 B/op. All header cases measured 352 B/op across variants. Disabling tiering changed the two-header comparison to 512 versus 352 B/op. Absolute timings varied between harnesses. These observations cover constructor costs on one machine and exclude broker traffic, serialization and persistence. The older constructor accepts malformed UTF-16 and serves only as a timing reference.

## Worker exit during outbox settlement

Both broker launchers run [Recovery](../../examples/Messaging/Recovery/Program.cs) with a fresh SQLite database for each scenario. Each worker waits for publisher confirmation and a committed inbox effect. The receiver withholds its acknowledgement. The launchers require exit code 73 for each worker, restart the broker, then start fresh processes. Recovery waits for the original delivery before attempting any new publication.

| Exit point | Queue | Pending rows at restart | Expected recovery |
| --- | --- | ---: | --- |
| Independent cancellation after confirmation | Classic | 1 | Recover the lease and republish |
| Immediately before the relay deletes the row | Quorum | 1 | Recover the lease and republish |
| Immediately after the delete reports one affected row | Quorum | 0 | Verify the relay stays idle |

The [EF interceptor](../../examples/Messaging/Recovery/SettlementBoundary.cs) runs only in the example. Each case must finish with one inbox receipt, one matching business effect and zero pending rows. A separate local trial against the packages from [CI run 52348101108](https://github.com/seifmoustafa/AstraFlow/actions/runs/52348101108) used PostgreSQL 18 and SQL Server LocalDB 17 with provider retries. Both delete boundaries passed on both classic and single-node quorum queues for each provider. These eight provider cases used isolated fixtures outside CI. The tests demonstrate deduplication for this transaction and event identity. They do not establish exactly-once delivery or power-loss tolerance.

## Quarantine route interruption

The live broker check removes only the probe's empty quarantine queue, exhausts the two configured handler attempts and restores the queue after 1.2 seconds. It requires the original body, message ID and correlation ID in quarantine without a third handler call.

A separate local RabbitMQ 4.4.2 trial used one attempt and prefetch one. Before the fix, a missing queue triggered 881 classic and 88 quorum handler calls in 1.2 seconds. With bounded retries of the returned copy, each handler ran once. A following delivery proved the original had settled before shutdown. Both queues then contained one matching quarantine copy and no original. A longer classic outage allowed another handler call after the retry budget elapsed. Stopping a quorum consumer during backoff returned its unsettled delivery.

The quarantine publish and original acknowledgement are separate operations. In a timed shutdown trial the classic queue retained the original alongside a confirmed quarantine copy. Deduplicate by message ID when replaying quarantined work. These observations cover a disposable single node.

## Application regression evidence

The RabbitMQ probe in `examples/Messaging/BrokerChecks.cs` sends two derived records through one base contract. It uses explicit `JsonDerivedType` registrations and a stable `kind` discriminator. Between valid deliveries it injects an unknown discriminator under the same AMQP contract. The check requires the original bytes and message ID in quarantine, no delivery to the application for that message, and intact derived fields on both valid events.

A separate private integration trial used the full API entry point under WebApplicationFactory with a disposable PostgreSQL database and RabbitMQ. The host consumed the PR packages from [CI run 52296611620](https://github.com/seifmoustafa/AstraFlow/actions/runs/52296611620). The trial added a typed endpoint and a test bridge from an integration event to the application's existing custom-field deletion handler. The fixture first verified rejection of an unscoped insert. Only data setup used the application's test-fixture scope.

Fresh database reads verified that a typed publish cleared one matching reference. During a broker outage the API remained live, publication failed and the rows were unchanged. After recovery an interface-typed publish cleared a second reference. Replaying the first event left the same two references cleared. A different target and a different entity type sharing the original target ID remained intact. This verifies idempotent cleanup in a test host. The bridge is trial code, and the test does not establish production authorization or exactly-once delivery.

The packed-feed run passed 680 Venue application, 108 Venue domain and 467 Portfolio unit tests. All 28 opt-in database cases were then executed separately against disposable PostgreSQL and SQL Server LocalDB instances. Of these, 25 passed. The same three failures appear in the saved 2.6.0 control logs.

- PostgreSQL rescheduling rejected a missing idempotency key.
- SQL Server concurrent draft creation failed assertions for both calls.
- SQL Server schema rollback could not locate migration 20261007193640_FixVenueIssues.

A separate isolated fixture experiment bound the rescheduling key by name, seeded a published resource and selected the actual SQL Server initial migration. All 28 database cases passed independently. The combined run then exposed concurrent PostgreSQL schema migrations (707 of 708 passed). Placing only the two shared-schema classes in one xUnit collection produced two 708/708 runs on fresh databases, with no skipped tests. The other 147 runtime assemblies were unchanged. The original application fixtures remain unmodified. A separate RabbitMQ regression reproduced unbounded requeue on an independent consumer timeout. The corrected transport quarantines it after two configured attempts and preserves redelivery on actual shutdown.

## Confirmed RabbitMQ delivery under load

On a disposable Windows RabbitMQ 4.4.2 node, each configuration ran a 1,000-order smoke workload followed by a 20,000-order measurement. See [the load probe](../../examples/Messaging/README.md) for reproduction, retry injection and timing boundaries.

| Publisher connections | Orders | Expected retries observed | Seconds | Orders/s | p50 ms | p95 ms | p99 ms |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 20,000 | 200 | 277.85 | 72.0 | 208.33 | 311.78 | 571.95 |
| 4 | 20,000 | 200 | 68.98 | 290.0 | 20.29 | 183.12 | 231.02 |

All 42,000 orders including smoke runs matched IDs, payloads and correlation. Every injected failure retried once. Work and quarantine queues were empty after consumer shutdown. Both runs subsequently passed the separate broker restart and durable replay checks. No interruption occurred during these timed samples.

The four-connection configuration increased throughput on this node while retaining mandatory routing and confirms. It also requires more connections and permits reordering. Keep the single publisher when ordering or connection limits matter. These single samples do not characterize cluster performance or establish a service-level target.

## Durable partition consistency

The store checks the required collections, verifies workflow versions against receipt counts and validates pending delivery IDs, deadlines and recorded content fingerprints before publishing or replacing the snapshot. The regression suite covers missing histories and inconsistent rows. A separate compatibility trial wrote a completed workflow with a pending receipt using e22242f. The candidate reopened it, published the receipt with its original multilingual headers and suppressed an identical enqueue.

A local in-memory storage adapter isolated snapshot parsing from disk I/O. Each process performed 50 warmups and 100 timed duplicate reads of one state with 1 KiB string messages. Across three processes, the median of the process medians at 500 pending deliveries rose from 2.96 ms to 6.20 ms. Allocations rose from 1.11 MB to 1.41 MB per read. These samples measured the validation implementation before the final deadline and cancellation checks. The full scan trades latency for detection of inconsistent history before work is dispatched. Use bounded partitions and measure with the target storage provider.

### Windows file snapshot contention

Concurrent cancellation and dispatch from two processes exposed an overwrite failure on Windows at `7fa29c9`. Serializing readers with writers at `6175097` stopped that failure but delayed unrelated reads. The updated implementation lets readers share the file lock. A temporary writer hint gives existing readers a chance to finish. Deferral is bounded, and only the exclusive lock authorizes replacement. A stale hint can delay reads. The store offers no fairness guarantee.

A local .NET 10 trial alternated the exclusive and shared implementations for four rounds. Each process warmed up with 40 reads, then validated 1,024 duplicate receipt reads per concurrency level on a single 1 KiB state. The table shows medians across rounds. This measures local snapshot reads, excluding broker traffic.

| Readers | Exclusive reads/s | Shared reads/s | Exclusive p50 / p99 (ms) | Shared p50 / p99 (ms) |
| --- | ---: | ---: | ---: | ---: |
| 1 | 1,524 | 1,617 | 0.58 / 1.83 | 0.56 / 1.47 |
| 4 | 1,342 | 3,411 | 0.59 / 45.83 | 1.15 / 2.54 |
| 8 | 1,246 | 4,467 | 0.62 / 140.60 | 1.70 / 4.32 |

Under contention, typical individual reads took longer while throughput and tail latency improved. A shared-lock prototype without writer preference exhausted its retries with 32 continuous readers. With the hint, five runs each at 8 and 32 readers completed 20 enqueue/cancel operations per run. Ten separate batches of eight simultaneous writers preserved every ID.

Two Windows processes also competed to cancel or dispatch 64 scheduled messages plus two ordered controls per queue type on RabbitMQ 4.4.2. With the locally packed Outbox assembly, classic and single-node quorum queues contained exactly the 102 winning dispatch IDs. The 30 cancelled deliveries stayed absent. Reopening the partitions produced no replay. The workflow tests cover overlapping reads, exclusive replacement, cancellation, stale hints and the dispatch race.

## Dependency verification

Restore the solution before running `scripts/verify-native-dependencies.ps1 -Packed` against Release packages. The check covers 80 restored projects including nested broker examples, benchmarks and samples. It checks all nine native package identities, target assemblies and any additional DLLs in those archives. The template source is checked for build references. Its restored graph is checked separately by `scripts/verify-package-install.ps1` after generating an application from the packed template. The same check runs on each explicit consumer restore in that script.

The restore check examines package IDs and the file inventory in `project.assets.json`. A differently named package can still bundle a MassTransit assembly, analyzer or MSBuild import. The check rejects matching paths ending in `.dll`, `.exe`, `.winmd`, `.props` or `.targets` even when the current target framework does not select the file. It does not inspect the contents of every third-party binary.

Run `scripts/tests/verify-native-dependencies.Tests.ps1` to reproduce rejection of missing and mismatched graphs, a transitive dependency in a nested example, bundled assets under an unrelated package ID and a forbidden build reference in a sample. A documentation-only mention in the package file list is allowed.

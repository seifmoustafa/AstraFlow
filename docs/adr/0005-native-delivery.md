# ADR-0005 — Support boundaries for native delivery

**Proposed for review on [PR #132](https://github.com/seifmoustafa/AstraFlow/pull/132).** The code is active on the branch. Release and operational support remain undecided. Messaging, transport, persistence and release maintainers must approve their respective boundaries.

## Problem and alternatives

Application owners need to know when a send can be repeated, what survives shutdown and who repairs an outage. Retaining the unpublished adapter on main would keep an external messaging framework in the build. Shipping only in-memory contracts would leave broker integration to each host. The preferred candidate combines optional native packages with RabbitMQ.Client in Transport and a separate relational integration. Defer a provider if its recovery claims cannot be demonstrated. Do not add another bus or require a broker in the core package.

## Proposed support contract

| Boundary | Source behavior and host obligation |
| --- | --- |
| Addressing and wire format | [Endpoint](../../src/AstraFlow.Transport/RabbitMqEndpoint.cs) and [wire codec](../../src/AstraFlow.Transport/RabbitMqWire.cs) use bounded JSON, a contract identifier and message ID. Pin an explicit contract across processes, register known derived types, version changes and protect the broker and quarantine as sensitive storage. Validate routing, binding and queue type before deployment. |
| Publish and readiness | [RabbitMqTransport](../../src/AstraFlow.Transport/RabbitMqTransport.cs) uses mandatory publication and publisher confirms. Readiness observes local connection, channel and cancellation state. A publisher cannot infer consumer health or queue survival. A timeout can leave acceptance unknown. Retry the same logical delivery with a stable ID and equivalent contents. |
| Receive and failure | A local retry budget applies per broker delivery. Assign one retry owner to avoid multiplying attempts. Confirm quarantine before acknowledging a failed original. A failed quarantine publish must leave the original recoverable. A crash between confirmation and acknowledgement can duplicate the copy. Restrict and audit manual replay. |
| Persistence | [IMessageStore](../../src/AstraFlow.Outbox/IMessageStore.cs) represents one trusted partition. Bind partitions to authenticated application context. Persist the logical key, receipt identity and content fingerprint consistently across retries. Reject changed content under the same identity. A stale owner may have published before losing its lease. Require idempotent external effects. |
| Business transaction | [TransactionalInbox](../../src/AstraFlow.Outbox.EntityFrameworkCore/TransactionalInbox.cs) can share an EF transaction with staged changes. Keep network calls outside it. The optional [partition snapshot](../../src/AstraFlow.Outbox.EntityFrameworkCore/EfMessageStore.cs) uses a different storage model. A snapshot commit alone cannot make a separate application write atomic. |
| Operations | The host owns TLS, credentials, topology, cancellation and drain deadlines, migrations, backups, monitoring, quarantine and retention. Keep receipts beyond the maximum replay window. Treat file snapshots as bounded single-host storage. Scheduling is one-shot and transitions do not implement deterministic orchestration replay. |

## Compatibility and promotion

The nine native projects target .NET 8, 9 and 10. The EF integration targets .NET 10. See the [dependency inventory](../strategy/ecosystem-portfolio.md) and [application guide](../messaging.md). Consumers of the earlier unpublished adapter must replace its registrations explicitly. Assume no shared wire, storage or topology compatibility. Test old and new queues separately, reconcile pending records and duplicates, retain the prior reader and a recoverable backup, and rehearse rollback before directing traffic to the candidate. Do not replay a live backlog blindly.

Review the [recorded trials](../evidence/native-messaging.md) against the [validation matrix](../strategy/validation-matrix.md). Require real provider and broker evidence for each advertised combination. Block on data loss, acknowledgement before a required commit, unrecoverable leases, unbounded retry or partition leakage. Reopen before changing wire identity, schema, retry ownership or provider scope. A new transport requires its own failure tests and an operations owner.

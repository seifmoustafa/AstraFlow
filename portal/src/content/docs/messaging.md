# Messaging, consumers and transactional delivery

The 2.7.0 candidate separates typed delivery, broker integration and relational persistence. An application can use any of the three without changing mediator contracts.

| Install | Purpose | Target |
| --- | --- | --- |
| `AstraFlow.Messaging` | Typed messages, consumer contracts, tracing and a test bus | .NET 8, 9 and 10 |
| `AstraFlow.Messaging.MassTransit` | Adapt scoped publish endpoints and receive contexts using MassTransit 8.5.13 | .NET 8, 9 and 10 |
| `AstraFlow.Outbox.EntityFrameworkCore` | Stage messages and coordinate relational receipts with EF Core 10 | .NET 10 |

## Test a consumer without a broker

```csharp
using AstraFlow.Messaging;

var bus = new InMemoryMessageBus<OrderAccepted>([new Recorder()]);
var delivery = new MessageDelivery<OrderAccepted>(
    Guid.NewGuid(), new OrderAccepted(Guid.NewGuid()));
await bus.PublishAsync(delivery);
Console.WriteLine(bus.CompletedMessageIds.Count);

public sealed record OrderAccepted(Guid EventId);

public sealed class Recorder : IMessageConsumer<OrderAccepted>
{
    public Task ConsumeAsync(MessageDelivery<OrderAccepted> delivery,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}
```

The in-memory bus invokes its registered consumers sequentially per publish and stops on failure. It keeps completed IDs for the lifetime of the bus, so use a fresh instance for each test. Parallel publishes may overlap. Treat payloads as immutable. The caller owns consumer lifetimes. The bus provides no storage, automatic retries or duplicate suppression.

## Connect an existing MassTransit host

Register the two adapters in the host that already owns the bus. Add the consumer inside its existing MassTransit configuration.

```csharp
using AstraFlow.Messaging;
using AstraFlow.Messaging.MassTransit;
using MassTransit;

services.AddScoped<IMessagePublisher<OrderAccepted>, MassTransitMessagePublisher<OrderAccepted>>();
services.AddScoped<IMessageConsumer<OrderAccepted>, Recorder>();
services.AddMassTransit(bus =>
{
    bus.AddConsumer<MassTransitMessageConsumer<OrderAccepted>>();
    bus.UsingInMemory((context, transport) => transport.ConfigureEndpoints(context));
});
```

The adapter preserves the transport ID, rejects a missing or empty ID and forwards cancellation and exceptions. Configure topology, transport authentication, receive endpoints, dead lettering and retry policy with MassTransit. Check endpoint names for collisions when registering multiple closed generic consumers. Use explicit distinct receive endpoints when needed. Add `AstraFlow.Messaging` and `AstraFlow.Outbox` to the host's activity source subscriptions. Enable the transport's own instrumentation and propagation for cross-process traces. AstraFlow records operation names and outcomes without payloads, event IDs or exception descriptions.

Run the [standalone sample](https://github.com/seifmoustafa/AstraFlow/tree/main/examples/Messaging) to exercise an in-memory transport or a local RabbitMQ broker. Two separate transport messages share one business event ID. The in-memory receipt resets on restart.

The [recovery probe](https://github.com/seifmoustafa/AstraFlow/tree/main/examples/Messaging#exercise-a-worker-crash-and-broker-restart) uses a disposable RabbitMQ instance and SQLite. It injects cancellation after publication and stops the worker after the inbox commits but before acknowledgement. After restarting the broker, verify redelivery before allowing the relay to reclaim the lease. The original delivery and the retry must leave one durable business effect.

## Commit business changes and outgoing messages together

In the application context, call `modelBuilder.AddAstraFlowOutbox()` inside `OnModelCreating`. Import `AstraFlow.Outbox.EntityFrameworkCore`, create and review migrations, then deploy both tables. The host controls the schema, payload protection and retention. Choose one outbox owner per business operation.

```csharp
db.Orders.Add(order);
db.EnqueueMessage(Guid.NewGuid(), "orders.accepted.v1", encodedEvent);
await db.SaveChangesAsync(cancellationToken);
```

Use a globally unique delivery ID. Stage the encoded bytes in the same context and commit with business data. The outbox copies the byte array and stores the current W3C trace parent when available. Protect bytes before staging and route through a trusted versioned contract allowlist. Never select arbitrary CLR types from incoming data.

## Relay committed messages

Implement `IMessagePublisher<StoredMessage>` to map the stored kind and bytes to the appropriate transport contract. Preserve `delivery.MessageId` when forwarding. Signal success only after the transport accepts the publish. A scoped publisher requires a matching scope per dispatch or a scope-creating adapter.

```csharp
var relay = new OutboxRelay<OrdersContext>(factory, publisher, new RelayOptions
{
    LeaseDuration = TimeSpan.FromMinutes(2),
    MaxFailures = 3,
    RetryDelay = TimeSpan.FromSeconds(10),
    IsTransient = error => error is TimeoutException
});
await relay.RunAsync(TimeSpan.FromSeconds(1), outcome => Console.WriteLine(outcome), stoppingToken);
```

Await this loop from a background service or call `DispatchAsync` once per iteration. Each dispatch attempts one row. Conditional updates use a unique lease token. A stalled publisher can outlive its lease and publish twice, but cannot acknowledge a replacement worker's claim. Use synchronized clocks, bounded broker calls and a lease longer than the expected publish time. Avoid holding an ambient database transaction around the relay. There is no global ordering guarantee.

The relay selects the earliest eligible UTC timestamp, breaking ties by message ID. New messages use the staging time and manual replays use the requeue time. This lets due retries and expired leases compete with incoming traffic. Keep producer and relay clocks synchronized.

Successful publishes remove the row. Transient failures wait for the retry delay. Other publish failures and exhausted retries quarantine the row. Observe outcomes and alert on quarantine. Inspect the protected database record, fix the underlying cause and call `RequeueAsync(messageId)` for an approved replay. Storage, policy and observer errors propagate to the host. Shutdown during delivery or a crash after broker acceptance can cause redelivery after lease expiry. An OperationCanceledException from the caller or transport propagates without consuming the failure budget. The row becomes eligible again after lease expiry. If a transport uses cancellation to signal a timeout that should count toward the limit, translate that timeout to TimeoutException in the publisher while preserving caller cancellation.

## Deduplicate business effects

```csharp
var inbox = new TransactionalInbox<OrdersContext>(factory);
bool applied = await inbox.ExecuteAsync(trustedPartition, businessEventId, fingerprint,
    (db, token) =>
    {
        db.Receipts.Add(new Receipt { EventId = businessEventId });
        db.EnqueueMessage(outgoingId, "orders.recorded.v1", encodedReceipt);
        return Task.CompletedTask;
    }, cancellationToken);
```

Authenticate, authorize and validate the message before calling the inbox, including on replays. Derive a canonical tenant and consumer partition from trusted context. Use a stable business event ID and compute the fingerprint from canonical payload bytes. A matching replay returns false. A changed fingerprint or a partition that collides under the database collation raises an error. Limit the partition to 150 characters and fingerprint to 256. The host must enforce canonical identity and database access controls.

The receipt, business changes and outgoing messages commit in one transaction. Keep external effects outside the callback. The provider's execution strategy may retry the transaction after transient failures, and an uncertain prior commit can be observed as a replay. Acknowledge successful commits and matching replays. Keep receipts longer than the maximum redelivery window. Test conflicting duplicates, restart, rollback and recovery on each deployed provider. This is at-least-once processing.

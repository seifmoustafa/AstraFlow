# Messaging, consumers and transactional delivery

## Planned messaging package IDs for 2.7.1

| 2.7.0 package ID | 2.7.1 replacement |
| --- | --- |
| `AstraFlow.Bus` | `AstraFlow.Messaging.Bus` |
| `AstraFlow.Transport` | `AstraFlow.Messaging.RabbitMQ` |
| `AstraFlow.Delivery` | `AstraFlow.Messaging.Delivery` |

For 2.7.0, keep the current IDs. When upgrading to 2.7.1, update package references and any central version pins together. Keep existing C# namespaces, including `using AstraFlow.Bus;` and `using AstraFlow.Transport;`. The assembly names are unchanged. Each old ID at 2.7.1 is a compatibility package that pulls in its replacement. Use one ID per component and align all AstraFlow versions before restoring.

AstraFlow 2.7.0 separates typed delivery, broker integration and relational persistence. An application can use any of the three without changing mediator contracts.

For multiple event shapes on one queue, choose an explicit `ContractName` and register each permitted derived type with a stable `JsonDerivedType` discriminator on the base contract. Keep unknown discriminators disabled. The default System.Text.Json handling sends an unrecognized discriminator to quarantine through the transport. Verify old and new consumers before introducing a new type. Never resolve a CLR type from a message header.

| Install | Purpose | Target |
| --- | --- | --- |
| `AstraFlow.Messaging` | Typed messages, consumer contracts, tracing and a test bus | .NET 8, 9 and 10 |
| `AstraFlow.Bus` | Dispatch messages to scoped consumers with ordered middleware. | .NET 8, 9 and 10 |
| `AstraFlow.Transport` | Publish and receive typed JSON messages on durable RabbitMQ queues. | .NET 8, 9 and 10 |
| `AstraFlow.Delivery` | Classify transient failures and limit retries. | .NET 8, 9 and 10 |
| `AstraFlow.Workflows` | Correlate incoming events with durable state transitions. | .NET 8, 9 and 10 |
| `AstraFlow.Scheduling` | Schedule, cancel and dispatch deferred messages. | .NET 8, 9 and 10 |
| `AstraFlow.Outbox` | Store pending deliveries and coordinate replay. | .NET 8, 9 and 10 |
| `AstraFlow.Messaging.Testing` | Observe test deliveries without retaining their payloads. | .NET 8, 9 and 10 |
| `AstraFlow.Messaging.Diagnostics` | Observe bus lifecycle, latency and retries. | .NET 8, 9 and 10 |
| `AstraFlow.Outbox.EntityFrameworkCore` | Stage messages and coordinate relational receipts with EF Core 10 | .NET 10 |

## Test a consumer without a broker

Create a console application with the .NET 11 SDK. Use `net10.0` if you have the .NET 10 SDK. Both applications use the package's `net10.0` assembly.

```bash
dotnet new console -n ReceiptDemo -f net11.0
cd ReceiptDemo
dotnet add package AstraFlow.Messaging --version 2.7.0
```

Replace `Program.cs` with this code and run `dotnet run`. The program prints `1` after the consumer completes.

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

## Connect a RabbitMQ worker

Reference AstraFlow.Transport and AstraFlow.Bus. Supply a RabbitMQ.Client connection factory from host configuration. Use TLS and broker permissions appropriate to the deployment. Keep credentials out of application logs. Register a single outbound publisher and the consumer types in the application service collection.

```csharp
using AstraFlow.Bus;
using AstraFlow.Messaging;
using AstraFlow.Transport;
using Microsoft.Extensions.DependencyInjection;

var endpoint = new RabbitMqEndpoint("orders", "billing.orders", "accepted")
{
    ContractName = "orders.accepted.v1",
    PrefetchCount = 16,
    Concurrency = 4
};
await using var transport = new RabbitMqTransport<OrderAccepted>(factory, endpoint);
var services = new ServiceCollection();
services.AddSingleton<IMessagePublisher<OrderAccepted>>(transport);
services.AddAstraFlowBus<OrderAccepted>();
services.AddAstraFlowConsumer<OrderAccepted, Recorder>();
await using var root = services.BuildServiceProvider(validateScopes: true);
var worker = root.GetRequiredService<IMessageBus<OrderAccepted>>();
await transport.StartAsync(worker, stoppingToken);
try
{
    await worker.PublishAsync(delivery, stoppingToken);
    await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
}
catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
finally
{
    using var drain = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    await transport.StopAsync(drain.Token);
    await worker.StopAsync(drain.Token);
}
```

Use the order contract, delivery and recorder above inside a host with a stopping token. Publish waits for broker confirmation. Consumers sharing one queue compete for messages. Use a distinct queue per subscriber for independent copies. Consumers must tolerate replay after lost acknowledgements. Configure retries at one layer to avoid multiplying attempts. A consumer timeout counts toward MaxAttempts while the transport token is active. Transport shutdown leaves unsettled work available for redelivery. Inspect failed deliveries before replaying them.

The default direct exchange binds the queue to the exact publishing key. To receive a family of topics, set a separate binding pattern. This endpoint publishes `order.eu.accepted` and subscribes to accepted orders from any single region.

```csharp
var regional = new RabbitMqEndpoint("orders.topic", "billing.accepted", "order.eu.accepted")
{
    ContractName = "orders.accepted.v1",
    ExchangeKind = RabbitMqExchangeKind.Topic,
    BindingKey = "order.*.accepted",
    UseQuorumQueues = true
};
```

In topic bindings, `*` matches one word and `#` matches zero or more. Publish concrete keys without wildcards. Use `RabbitMqExchangeKind.Fanout` with no binding key to send a copy to every bound queue. Use distinct queues for independent subscribers and the same queue for competing workers. Keep each subscription compatible with its configured message contract.

`UseQuorumQueues` explicitly requests quorum for both the work and quarantine queues. The default uses the broker configuration. A publisher also declares its endpoint topology. Existing exchanges and queues must have compatible types. Use new names and plan a traffic migration when changing types. Removing a binding from configuration does not remove a previously declared durable binding.

Application headers are copied at creation. Use up to 32 unique names ignoring case, each at most 64 ASCII letters, digits, dots, underscores or hyphens. Values are limited to 1024 UTF-8 bytes and total header content to 8192 bytes. Correlation IDs (up to 255 UTF-8 bytes), header values and RabbitMQ names must contain well-formed Unicode. AstraFlow rejects unpaired surrogates before sending or storing the message. Treat all inbound context as untrusted.

Use `IMessagePublisher<T>` and `IMessageConsumer<T>` for another transport. The adapter owns serialization, routing and acknowledgement. Subscribe to the `AstraFlow.Messaging.Diagnostics` meter and activity source to observe bus activity. Local health does not prove broker availability.

If a JSON converter or contract constructor rejects a message, the transport sends the original body to quarantine without invoking the consumer. It waits for broker confirmation before acknowledging the delivery. Keep decoding deterministic. Put network calls and other retryable work in the consumer, where `MaxAttempts` applies. Monitor quarantine after changing serializer settings because configuration errors can reject valid messages too.

If RabbitMQ returns a quarantine publish as unroutable, the transport keeps the original delivery unacknowledged and retries the copy after 1, 2, 4 and 8 seconds. Each wait occupies a consumer slot. Other publishers can continue. Restore the quarantine queue promptly. A fifth return causes requeue, so the handler can run again on redelivery. Stopping the transport interrupts the wait and channel closure returns unsettled work. Keep consumers idempotent.

When the broker cancels a subscription, for example after queue deletion, `RabbitMqTransport<T>.IsReady` becomes false once the notification arrives. A transport that also publishes rejects new publishes while it is unavailable. Check why the queue was removed before calling `StopAsync` and `StartAsync` to redeclare the topology and resubscribe. Recreating a deleted queue cannot recover its previous contents. A publisher-only transport has no consumer notifications. Always handle failed publish confirmations.

Use `FileMessageStore<T>` on one host or `EfMessageStore<TContext, T>` with `AddAstraFlowMessageStore()` for small workflow partitions. Use a separate trusted partition for each tenant and contract. Each operation reads the whole snapshot and checks receipt counts against workflow versions and pending content against the recorded delivery fingerprints. Bound the backlog and monitor retained history as both affect read latency. For large queues, consider the row-based relational outbox below.

On Windows, file snapshot reads and replacements share a partition lock. Pass a cancellation token to bound the wait. Keep all processes on the same store version and avoid opening the live snapshot in tools that block replacement.

Allow enough lease time for storage, deserialization and broker confirmation. If the lease has expired when deserialization finishes, dispatch returns `LeaseLost` without starting publication. Expiry during a publish cannot retract a message already sent. Keep consumers idempotent and use synchronized clocks across workers.

If a partition fails validation, stop dispatch for that partition, preserve the snapshot and investigate before restoring a known-good backup. Reconcile external effects before replaying. Deleting a damaged snapshot also deletes deduplication history. These consistency checks cannot detect every form of data loss. Protect storage access and maintain backups.

## Commit business changes and outgoing messages together

If your host directly references `Microsoft.Extensions.DependencyInjection`, choose a version that satisfies your EF Core provider. The messaging examples use 10.0.16. A host pinned to 10.0.2 can hit NuGet downgrade error `NU1605` when adding the EF Core outbox. Update the host reference and restore again.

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

Await this loop from a background service or call `DispatchAsync` once per iteration. Each dispatch attempts one row. Use synchronized clocks and a lease longer than the expected claim and publish time. Avoid holding an ambient database transaction around the relay. There is no global ordering guarantee.

The relay checks its clock after claiming and again before settling a row. If it observes expiry, it returns `RelayOutcome.LeaseLost` without deleting, delaying or quarantining the row. The expired attempt does not consume the retry budget. Conditional database writes also check the lease token and deadline so a replacement worker keeps its claim. A broker may already have accepted the message. Keep consumers idempotent and investigate repeated lease losses.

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

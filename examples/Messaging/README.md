# Deliver a message to an AstraFlow handler

From the repository root run `dotnet run --project examples/Messaging`. The default bus stays in memory. Two publishes share a business event ID but use distinct transport IDs. The [MassTransit bridge](../../docs/messaging.md) dispatches both to a scoped consumer and mediator handler. Expect one insertion and one duplicate. A redelivery of the first message alone cannot satisfy the check. The optional bridge uses MassTransit 8.5.13. Only this sample selects the RabbitMQ transport.

For RabbitMQ, provision a disposable local broker with a dedicated empty `astraflow-demo` virtual host and one account limited to it. Inject `RABBITMQ_USER` and `RABBITMQ_PASSWORD` into the process and run `dotnet run --project examples/Messaging -- --rabbitmq`. Use one instance. Remove the disposable host after testing. This demo ignores unrelated IDs and is unsafe on shared queues. Review transport versions and licensing before adoption.

## Exercise a worker crash and broker restart

Use an empty, disposable RabbitMQ instance bound to loopback with a dedicated `astraflow-demo` virtual host and the credentials described above. Set `RABBITMQ_PORT` if the recovery probe uses a port other than 5672. Keep the same broker data directory and node identity across the restart. Only restart a broker you created for this test.

Build the .NET 10 probe, choose a fresh SQLite file and run the first phase as a separate process. For example, in PowerShell from the repository root:

```powershell
dotnet build examples/Messaging/Recovery -c Release
$probe = 'examples/Messaging/Recovery/bin/Release/net10.0/Recovery.dll'
$db = Join-Path ([IO.Path]::GetTempPath()) ("recovery-" + [guid]::NewGuid() + ".sqlite")
dotnet $probe crash $db
if ($LASTEXITCODE -ne 73) { throw "Unexpected worker exit" }
```

The worker stages an event, publishes it to a durable queue and waits for the consumer to commit an inbox receipt and one business effect. The probe then injects an independent cancellation at the publisher boundary, simulating an unknown outcome after broker acceptance. It exits with code 73 before consumer acknowledgement and before outbox completion.

Stop and restart the disposable broker with its data intact. Once it is ready, run the following from the same shell:

```powershell
dotnet $probe recover $db
if ($LASTEXITCODE -ne 0) { throw "Recovery failed" }
```

The second worker must receive the original delivery **before** publishing again. It reclaims the expired lease, republishes the same event and checks that both duplicates were suppressed. The transport ID and business event ID stay fixed. A test-only replay flag distinguishes the relay attempt from broker redelivery. The receipt fingerprint covers the event ID, the entire business payload in this example. Expect one durable effect. Each phase has a 60-second timeout. Discard the test broker, queues and SQLite file afterward.

This exercises an abrupt worker exit and an orderly broker restart. Power loss, disk failure and cluster failover require separate tests.

## Production checklist

- Authenticate publishers and resolve tenant and permissions from trusted context. Validate message schema and reject malformed inputs before dispatch. Avoid logging bodies, credentials or tenant identifiers.
- The dictionary resets on restart. Persist an inbox key per tenant, operation and event ID with a unique constraint and payload fingerprint. Commit the receipt, business change and outgoing events together. On replay after commit, verify the fingerprint and skip duplicate effects. Roll back all three on failure.
- Choose one outbox owner. Acknowledge after commit and use a dispatcher for pending events. Pass cancellation through the mediator. Bound transport retries for transient faults, quarantine permanent failures and inspect error queues before controlled replay.
- Test concurrent duplicates, a crash after commit before acknowledgement, restart and redelivery, poison messages and tenant isolation on your broker. The in-memory check covers none of those durability guarantees.

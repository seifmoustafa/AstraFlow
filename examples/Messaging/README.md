# Deliver a message to an AstraFlow handler

From the repository root run `dotnet run --project examples/Messaging`. The default bus stays in memory. Two publishes share a business event ID but use distinct transport IDs. The [native messaging contracts](../../docs/messaging.md) deliver both to a consumer that creates a scope for the mediator handler. Expect one insertion and one duplicate. A redelivery of the first message alone cannot satisfy the check. AstraFlow.Messaging.RabbitMQ uses RabbitMQ.Client for its network connection.

For RabbitMQ, provision a disposable local broker with a dedicated empty `astraflow-demo` virtual host and one account limited to it. Inject `RABBITMQ_USER` and `RABBITMQ_PASSWORD` into the process and run `dotnet run --project examples/Messaging -- --rabbitmq`. Use one instance. Remove the disposable host after testing. This demo ignores unrelated IDs and is unsafe on shared queues. Review transport versions and licensing before adoption.

## Check delivery on .NET 8, 9 and 10

With Docker, Bash, Python 3, OpenSSL, the .NET 10 SDK and all three runtimes installed, run `CHECKOUT_MATRIX=true bash scripts/verify-rabbitmq-docker.sh` from the repository root. CI runs this command. Without the flag the launcher uses .NET 10.

Each runtime sends an order with a 255-byte correlation ID and a 1,024-byte header. Both end in a four-byte Unicode character. After a scoped retry and a durable workflow transition, the receipt consumer checks the exact values on a second RabbitMQ connection. The launcher permits patch updates within each runtime. Broker restart and worker recovery run on .NET 10.

## Run all live probes on Windows

Install a local RabbitMQ server distribution and matching Erlang runtime. From PowerShell 7 with the .NET 10 SDK installed, provide both installation directories. The launcher starts a disposable loopback node with new credentials, ports and a dedicated data directory. It never targets an existing service.

```powershell
./scripts/verify-rabbitmq.ps1 -RabbitMqHome 'D:/tools/rabbitmq_server-4.4.2' -ErlangHome 'D:/tools/otp'
```

The probe verifies mandatory confirmed publication, direct and wildcard topic bindings, fanout across quorum queues, concurrent dispatch, independent subscribers, header and correlation round trips, local retries, invalid JSON and wrong contract quarantine, cancellation and redelivery. It then starts a second worker, restarts the broker with the same data, and verifies automatic reconnection and durable inbox behavior. Set `-WorkRoot` to choose where diagnostic files and snapshots are retained. Use a private writable directory. The launcher removes the temporary credential file on exit. Use `-AdditionalChecks` to run an application against this test node before the restart. The script block must throw if a check fails.

For a disposable broker you manage yourself, run `dotnet run --project examples/Messaging -- --verify` with the same environment settings. This command exercises delivery and quarantine. Use the two-stage probe below to test restart recovery.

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

## Check quorum leader loss

Run `bash scripts/verify-rabbitmq-quorum.sh` with Docker, Bash 4+, curl, jq, OpenSSL and the .NET 10 SDK. The launcher creates three disposable RabbitMQ nodes on an isolated network and maps their client and management ports to loopback. It confirms an order, checks the queue has three online members, kills only its elected leader and waits for a different leader with two online members. A new publisher connects to a survivor and confirms a second order. A fresh consumer verifies both IDs and payloads in sequence and checks that the work and quarantine queues have drained.

The launcher also keeps a publisher and a consumer running on a second quorum queue. Both start on the node about to be stopped. The probe supplies an ordered endpoint resolver to the host-owned connection factory with automatic connection and topology recovery enabled. On this isolated loopback network the client requests a 10-second heartbeat, a 5-second connection timeout and a 1-second recovery interval. The probe requires both transports to lose and regain readiness before sending the next order. Choose timeouts for the actual deployment and handle ambiguous in-flight publishes separately. The launcher verifies both named connections on the original node and then on a survivor, with a delivery on each side of the outage. See `QuorumProbe.SwitchAsync` for the loopback test configuration. For production, use trusted broker addresses with TLS settings appropriate to each endpoint. A single configured endpoint cannot switch nodes on its own. The separate restart probe tests reconnecting to a restored endpoint.

Finally the probe keeps a publisher connected to the elected node and stops its last online peer. With only one of three nodes running, the test requires a negative acknowledgement or a caller deadline. After restoring the peer, the same publisher retries with the original ID and confirms a new order. The probe processes each actual delivery through a newly opened workflow store before acknowledging it. It requires one durable transition per unique order whether the broker delivers three or four messages. A timeout alone cannot tell a caller whether a broker committed the write. Preserve the original message ID on retry and deduplicate business effects. Node stops do not simulate every cross-host network partition.

## Measure delivery under load

The Docker launcher includes a 1,000-order smoke run. To compare one and four publisher connections on Windows, run the following on a disposable node. The launcher supplies credentials and shuts the broker down afterwards.

```powershell
./scripts/verify-rabbitmq.ps1 -RabbitMqHome 'D:/tools/rabbitmq_server-4.4.2' -ErlangHome 'D:/tools/otp' -AdditionalChecks {
    foreach ($publishers in 1,4) {
        dotnet run --project examples/Messaging -c Release --no-build -- --load 20000 $publishers
        if ($LASTEXITCODE) { throw "Load check failed with $publishers publisher(s)." }
    }
}
```

Use 100 to 100,000 orders per run. Sixteen producer tasks share one or four confirmed transports. The receiver allows eight concurrent callbacks with a prefetch limit of 32. Each tenth order carries 8 KiB of text, others carry 512 bytes. Every hundredth handler call by order index fails on its first attempt. The check requires exactly one successful delivery per ID, matching correlation and payload, the expected attempt counts and empty work and quarantine queues after stopping the receiver.

Latency runs from just before calling PublishAsync to successful consumer processing, including publisher contention and retries. Throughput includes waiting for all confirmations and handler completions. The check measures a local broker under bounded concurrency. It does not establish capacity for remote brokers or global ordering across connections.

## Production checklist

- Authenticate publishers and resolve tenant and permissions from trusted context. Validate message schema and reject malformed inputs before dispatch. Avoid logging bodies, credentials or tenant identifiers.
- The dictionary resets on restart. Persist an inbox key per tenant, operation and event ID with a unique constraint and payload fingerprint. Commit the receipt, business change and outgoing events together. On replay after commit, verify the fingerprint and skip duplicate effects. Roll back all three on failure.
- Choose one outbox owner. Acknowledge after commit and use a dispatcher for pending events. Pass cancellation through the mediator. Bound transport retries for transient faults, quarantine permanent failures and inspect error queues before controlled replay.
- Test concurrent duplicates, a crash after commit before acknowledgement, restart and redelivery, poison messages and tenant isolation on your broker. The in-memory check covers none of those durability guarantees.

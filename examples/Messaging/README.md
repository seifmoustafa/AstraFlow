# Deliver a message to an AstraFlow handler

From the repository root run `dotnet run --project examples/Messaging`. The default bus stays in memory. Two publishes share a business event ID but use distinct transport IDs. The [MassTransit bridge](../../docs/messaging.md) dispatches both to a scoped consumer and mediator handler. Expect one insertion and one duplicate. A redelivery of the first message alone cannot satisfy the check. The optional bridge uses MassTransit 8.5.13. Only this sample selects the RabbitMQ transport.

For RabbitMQ, provision a disposable local broker with a dedicated empty `astraflow-demo` virtual host and one account limited to it. Inject `RABBITMQ_USER` and `RABBITMQ_PASSWORD` into the process and run `dotnet run --project examples/Messaging -- --rabbitmq`. Use one instance. Remove the disposable host after testing. This demo ignores unrelated IDs and is unsafe on shared queues. Review transport versions and licensing before adoption.

## Production checklist

- Authenticate publishers and resolve tenant and permissions from trusted context. Validate message schema and reject malformed inputs before dispatch. Avoid logging bodies, credentials or tenant identifiers.
- The dictionary resets on restart. Persist an inbox key per tenant, operation and event ID with a unique constraint and payload fingerprint. Commit the receipt, business change and outgoing events together. On replay after commit, verify the fingerprint and skip duplicate effects. Roll back all three on failure.
- Choose one outbox owner. Acknowledge after commit and use a dispatcher for pending events. Pass cancellation through the mediator. Bound transport retries for transient faults, quarantine permanent failures and inspect error queues before controlled replay.
- Test concurrent duplicates, a crash after commit before acknowledgement, restart and redelivery, poison messages and tenant isolation on your broker. The in-memory check covers none of those durability guarantees.

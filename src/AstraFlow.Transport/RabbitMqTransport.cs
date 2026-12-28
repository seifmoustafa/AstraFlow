using System.Diagnostics;
using System.Text.Json;
using AstraFlow.Messaging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace AstraFlow.Transport;

/// <summary>
/// Owns a RabbitMQ connection, a confirmed publisher and an optional consumer for one JSON contract.
/// A successful publish confirms broker acceptance. Consumers must tolerate duplicate deliveries.
/// </summary>
public sealed class RabbitMqTransport<T> : IMessagePublisher<T>, IAsyncDisposable where T : class
{
    private readonly ConnectionFactory factory;
    private readonly RabbitMqEndpoint endpoint;
    private readonly RabbitMqWire<T> wire;
    private readonly SemaphoreSlim lifecycle = new(1);
    private readonly SemaphoreSlim publishing = new(1);
    private readonly SemaphoreSlim settling = new(1);
    private volatile Session? active;
    private bool disposed;

    /// <summary>Uses host-owned credentials, TLS, network and recovery settings. Does not modify the factory.</summary>
    public RabbitMqTransport(ConnectionFactory factory, RabbitMqEndpoint endpoint, JsonSerializerOptions? serializerOptions = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(endpoint);
        this.factory = factory;
        this.endpoint = endpoint;
        wire = new RabbitMqWire<T>(endpoint.Validate<T>(), endpoint.MaxBodyBytes,
            serializerOptions is null ? new JsonSerializerOptions() : new JsonSerializerOptions(serializerOptions));
    }

    /// <summary>Reports connection and channel state and observed consumer cancellation. An individual operation can still fail.</summary>
    public bool IsReady => active is { Ready: true };

    /// <summary>Connects and declares the durable topology. Pass a consumer to enable receiving on this instance.</summary>
    public async Task StartAsync(IMessageConsumer<T>? consumer = null, CancellationToken cancellationToken = default)
    {
        await lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (active is not null) throw new InvalidOperationException("Stop the transport before starting it again.");
            var connection = await factory.CreateConnectionAsync(cancellationToken).ConfigureAwait(false);
            var session = new Session(connection);
            try
            {
                var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true), cancellationToken)
                    .ConfigureAwait(false);
                session.Publisher = channel;
                var exchangeType = endpoint.ExchangeKind switch
                {
                    RabbitMqExchangeKind.Direct => ExchangeType.Direct,
                    RabbitMqExchangeKind.Topic => ExchangeType.Topic,
                    RabbitMqExchangeKind.Fanout => ExchangeType.Fanout,
                    _ => throw new InvalidOperationException("Unsupported exchange kind.")
                };
                var binding = endpoint.ExchangeKind == RabbitMqExchangeKind.Fanout
                    ? string.Empty : endpoint.BindingKey ?? endpoint.RoutingKey;
                var arguments = endpoint.UseQuorumQueues
                    ? new Dictionary<string, object?> { ["x-queue-type"] = "quorum" } : null;
                await channel.ExchangeDeclareAsync(endpoint.Exchange, exchangeType, durable: true,
                    autoDelete: false, cancellationToken: cancellationToken).ConfigureAwait(false);
                await channel.QueueDeclareAsync(endpoint.Queue, durable: true, exclusive: false, autoDelete: false,
                    arguments: arguments, cancellationToken: cancellationToken).ConfigureAwait(false);
                await channel.QueueDeclareAsync(endpoint.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false,
                    arguments: arguments, cancellationToken: cancellationToken).ConfigureAwait(false);
                await channel.QueueBindAsync(endpoint.Queue, endpoint.Exchange, binding,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
                if (consumer is not null)
                {
                    session.Receiver = await connection.CreateChannelAsync(new CreateChannelOptions(false, false,
                        consumerDispatchConcurrency: endpoint.Concurrency), cancellationToken).ConfigureAwait(false);
                    await session.Receiver.BasicQosAsync(0, endpoint.PrefetchCount, false, cancellationToken).ConfigureAwait(false);
                    var listener = new AsyncEventingBasicConsumer(session.Receiver);
                    // The broker can cancel a subscription while both channels stay open.
                    // Capture this session so late events cannot change a replacement transport.
                    listener.UnregisteredAsync += (_, _) =>
                    {
                        session.ConsumerCancelled = true;
                        return Task.CompletedTask;
                    };
                    listener.RegisteredAsync += (_, _) =>
                    {
                        session.ConsumerCancelled = false;
                        return Task.CompletedTask;
                    };
                    listener.ReceivedAsync += (_, args) => ReceiveAsync(session, consumer, args);
                    await session.Receiver.BasicConsumeAsync(endpoint.Queue, false, listener, cancellationToken).ConfigureAwait(false);
                }
                active = session;
            }
            catch
            {
                await session.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }
        finally { lifecycle.Release(); }
    }

    /// <summary>Publishes a persistent message with mandatory routing and waits for publisher confirmation.</summary>
    public Task PublishAsync(MessageDelivery<T> delivery, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        return MessageTelemetry.PublishAsync(async token =>
        {
            var session = active;
            if (session is not { Ready: true }) throw new InvalidOperationException("RabbitMQ transport is not ready.");
            var (properties, body) = wire.Encode(delivery);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, session.Token);
            await PublishConfirmedAsync(session, endpoint.Exchange, endpoint.RoutingKey, properties, body, linked.Token)
                .ConfigureAwait(false);
        }, cancellationToken);
    }

    private async Task PublishConfirmedAsync(Session session, string exchange, string key, BasicProperties properties,
        ReadOnlyMemory<byte> body, CancellationToken token)
    {
        await publishing.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await session.Publisher!.BasicPublishAsync(exchange, key, true, properties, body, token).ConfigureAwait(false);
        }
        finally { publishing.Release(); }
    }

    private async Task ReceiveAsync(Session session, IMessageConsumer<T> consumer, BasicDeliverEventArgs args)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(session.Token, args.CancellationToken);
        var token = linked.Token;
        try
        {
            if (!await TryConsumeAsync(consumer, args, token).ConfigureAwait(false))
            {
                // Keep the original pending until the broker confirms its unmodified body in quarantine.
                var properties = new BasicProperties(args.BasicProperties) { Persistent = true, Expiration = null };
                for (var delaySeconds = 1; ; delaySeconds *= 2)
                {
                    try
                    {
                        await PublishConfirmedAsync(session, "", endpoint.DeadLetterQueue, properties, args.Body, token)
                            .ConfigureAwait(false);
                        break;
                    }
                    catch (PublishException error) when (error.IsReturn && delaySeconds <= 8)
                    {
                        // A mandatory return proves there was no route. Keep the delivery unsettled
                        // during brief outages instead of immediately running the handler again.
                        await Task.Delay(TimeSpan.FromSeconds(delaySeconds), token).ConfigureAwait(false);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Channel closure returns unacknowledged deliveries to the broker.
            return;
        }
        catch
        {
            // A failed quarantine publish cannot justify acknowledging or dropping the original.
            await SettleAsync(session, args.DeliveryTag, false, token).ConfigureAwait(false);
            throw;
        }
        await SettleAsync(session, args.DeliveryTag, true, token).ConfigureAwait(false);
    }

    private async Task<bool> TryConsumeAsync(IMessageConsumer<T> consumer, BasicDeliverEventArgs args, CancellationToken token)
    {
        MessageDelivery<T> delivery;
        try { delivery = wire.Decode(args.BasicProperties, args.Body); }
        // Constructors and custom converters can reject a payload with application-defined
        // exceptions. Requeueing those immediately can starve the queue indefinitely.
        catch (Exception error) when (error is not OutOfMemoryException && !token.IsCancellationRequested)
        {
            return false;
        }
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await MessageTelemetry.ConsumeAsync(ct => consumer.ConsumeAsync(delivery, ct), token).ConfigureAwait(false);
                return true;
            }
            // Only transport shutdown bypasses the budget. A consumer deadline can also throw cancellation.
            catch when (!token.IsCancellationRequested)
            {
                if (attempt == endpoint.MaxAttempts) return false;
                await Task.Delay(endpoint.RetryDelay, token).ConfigureAwait(false);
            }
        }
    }

    private async Task SettleAsync(Session session, ulong tag, bool success, CancellationToken token)
    {
        await settling.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (success)
                await session.Receiver!.BasicAckAsync(tag, false, token).ConfigureAwait(false);
            else
                await session.Receiver!.BasicNackAsync(tag, false, true, token).ConfigureAwait(false);
        }
        finally { settling.Release(); }
    }

    /// <summary>Cancels in-flight work and closes the owned connection. A later start creates a new connection.</summary>
    public Task StopAsync(CancellationToken cancellationToken = default) => CloseAsync(false, cancellationToken);

    /// <summary>Stops the transport permanently.</summary>
    public async ValueTask DisposeAsync() => await CloseAsync(true, default).ConfigureAwait(false);

    private async Task CloseAsync(bool permanent, CancellationToken token)
    {
        await lifecycle.WaitAsync(token).ConfigureAwait(false);
        try
        {
            disposed |= permanent;
            var session = active;
            active = null;
            if (session is not null) await session.DisposeAsync().ConfigureAwait(false);
        }
        finally { lifecycle.Release(); }
    }

    private sealed class Session(IConnection connection) : IAsyncDisposable
    {
        private readonly CancellationTokenSource stopping = new();
        internal CancellationToken Token => stopping.Token;
        internal IChannel? Publisher { get; set; }
        internal IChannel? Receiver { get; set; }
        internal volatile bool ConsumerCancelled;
        internal bool Ready => !ConsumerCancelled && connection.IsOpen &&
            Publisher is { IsOpen: true } && Receiver is not { IsOpen: false };

        public async ValueTask DisposeAsync()
        {
            try { await stopping.CancelAsync().ConfigureAwait(false); }
            finally
            {
                try { await connection.DisposeAsync().ConfigureAwait(false); }
                finally { stopping.Dispose(); }
            }
        }
    }
}

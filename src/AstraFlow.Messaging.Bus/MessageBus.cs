using AstraFlow.Delivery;
using AstraFlow.Messaging;
using AstraFlow.Messaging.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace AstraFlow.Bus;

internal sealed class MessageBus<T>(IServiceScopeFactory scopes, ConsumerRegistration<T>[] consumers,
    int limit, DeliveryPolicy policy) : IMessageBus<T> where T : class
{
    private readonly object sync = new();
    private readonly SemaphoreSlim local = new(limit, limit);
    private readonly SemaphoreSlim outbound = new(limit, limit);
    private readonly AsyncLocal<Execution?> current = new();
    private BusState state = BusState.Running;
    private TaskCompletionSource? drained;
    private int running, waiting;
    private long completed, failed, cancelled, retries, routed;

    private sealed class Execution(SemaphoreSlim lane, Execution? parent)
    {
        internal readonly SemaphoreSlim Lane = lane;
        internal readonly Execution? Parent = parent;
        internal volatile bool Active = true;
    }

    public BusHealth Health
    {
        get
        {
            lock (sync)
                return new(state, running, waiting, completed, failed, cancelled, retries, routed);
        }
    }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            if (state == BusState.Draining)
                throw new InvalidOperationException("Cannot restart until admitted work has drained.");
            state = BusState.Running;
            return Task.CompletedTask;
        }
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RejectReentry(null);
        lock (sync)
        {
            if (running == 0 && waiting == 0)
            {
                state = BusState.Stopped;
                return Task.CompletedTask;
            }
            state = BusState.Draining;
            drained ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return drained.Task.WaitAsync(cancellationToken);
        }
    }

    public Task SendAsync(MessageDelivery<T> delivery, CancellationToken cancellationToken = default) =>
        RunAsync(MessageOperation.Send, delivery, cancellationToken);

    public Task ConsumeAsync(MessageDelivery<T> delivery, CancellationToken cancellationToken = default) =>
        RunAsync(MessageOperation.Consume, delivery, cancellationToken);

    public Task PublishAsync(MessageDelivery<T> delivery, CancellationToken cancellationToken = default) =>
        RunAsync(MessageOperation.Publish, delivery, cancellationToken);

    private void RejectReentry(SemaphoreSlim? lane)
    {
        for (var frame = current.Value; frame is not null; frame = frame.Parent)
            if (frame.Active && (lane is null || frame.Lane == lane))
                throw new InvalidOperationException("A bus operation cannot recursively enter its concurrency lane or stop its bus.");
    }

    private async Task RunAsync(MessageOperation operation, MessageDelivery<T> delivery, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        token.ThrowIfCancellationRequested();
        var lane = operation == MessageOperation.Publish ? outbound : local;
        RejectReentry(lane);
        lock (sync)
        {
            if (state != BusState.Running) throw new InvalidOperationException("The bus is not accepting work.");
            waiting++;
        }

        var entered = false;
        var success = false;
        var wasCancelled = false;
        try
        {
            await lane.WaitAsync(token).ConfigureAwait(false);
            entered = true;
            lock (sync)
            {
                waiting--;
                running++;
            }
            var frame = new Execution(lane, current.Value);
            current.Value = frame;
            try
            {
                await MessageDiagnostics.ObserveAsync(operation, ct => DispatchAsync(operation, delivery, ct),
                    delivery.Metadata.TraceParent, token).ConfigureAwait(false);
                success = true;
            }
            finally
            {
                frame.Active = false;
                current.Value = frame.Parent;
            }
        }
        catch (OperationCanceledException)
        {
            wasCancelled = true;
            throw;
        }
        finally
        {
            lock (sync)
            {
                if (entered)
                {
                    running--;
                    lane.Release();
                }
                else waiting--;
                if (success) completed++;
                else if (wasCancelled) cancelled++;
                else failed++;
                if (state == BusState.Draining && running == 0 && waiting == 0)
                {
                    state = BusState.Stopped;
                    drained!.SetResult();
                    drained = null;
                }
            }
        }
    }

    private async Task DispatchAsync(MessageOperation operation, MessageDelivery<T> delivery, CancellationToken token)
    {
        if (operation == MessageOperation.Publish)
        {
            await using var scope = scopes.CreateAsyncScope();
            var publishers = scope.ServiceProvider.GetServices<IMessagePublisher<T>>().Take(2).ToArray();
            if (publishers.Length != 1)
                throw new InvalidOperationException("Configure exactly one outbound publisher for this message.");
            await publishers[0].PublishAsync(delivery, token).ConfigureAwait(false);
            return;
        }

        if (consumers.Length == 0 || (operation == MessageOperation.Send && consumers.Length != 1))
            throw new InvalidOperationException("Send requires exactly one local consumer. Consume requires at least one.");
        foreach (var consumer in consumers)
        {
            var delivered = await policy.ExecuteAsync(delivery, consumer.Type,
                (index, ct) => AttemptAsync(consumer, delivery, index, ct), RouteAsync, token).ConfigureAwait(false);
            if (!delivered)
            {
                lock (sync) routed++;
                MessageDiagnostics.RecordRoutedFailure();
            }
        }
    }

    private async Task<bool> RouteAsync(DeliveryFailure<T> failure, CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var routes = scope.ServiceProvider.GetServices<IDeliveryFailureHandler<T>>().Take(2).ToArray();
        if (routes.Length > 1) throw new InvalidOperationException("Configure at most one failure handler per message type.");
        return routes.Length == 1 && await routes[0].HandleAsync(failure, token).ConfigureAwait(false);
    }

    private async Task AttemptAsync(ConsumerRegistration<T> consumer, MessageDelivery<T> delivery,
        int attempt, CancellationToken token)
    {
        if (attempt > 1)
        {
            lock (sync) retries++;
            MessageDiagnostics.RecordRetry();
        }
        await using var scope = scopes.CreateAsyncScope();
        var stages = scope.ServiceProvider.GetServices<IMessageMiddleware<T>>().ToArray();
        await Invoke(0).ConfigureAwait(false);

        Task Invoke(int index)
        {
            token.ThrowIfCancellationRequested();
            if (index == stages.Length)
                return consumer.Resolve(scope.ServiceProvider).ConsumeAsync(delivery, token);
            var called = 0;
            return stages[index].InvokeAsync(delivery, attempt, () =>
            {
                if (Interlocked.Exchange(ref called, 1) != 0)
                    throw new InvalidOperationException("Middleware invoked the next stage more than once.");
                return Invoke(index + 1);
            }, token);
        }
    }
}

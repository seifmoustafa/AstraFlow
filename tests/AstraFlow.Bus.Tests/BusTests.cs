using System.Diagnostics;
using System.Diagnostics.Metrics;
using AstraFlow.Delivery;
using AstraFlow.Messaging;
using AstraFlow.Messaging.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AstraFlow.Bus.Tests;

public sealed class BusTests
{
    private static readonly MessageDelivery<string> Delivery = new(Guid.NewGuid(), "body",
        new MessageMetadata("correlation", new Dictionary<string, string> { ["key"] = "value" }));

    private sealed class Log
    {
        public List<string> Items { get; } = [];
    }

    [Fact]
    public async Task DiagnosticsCountAttemptsSeparatelyAndExposeOnlyBoundedTags()
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == MessageDiagnostics.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = spans.Add
        };
        ActivitySource.AddActivityListener(listener);

        var counters = new List<(string Name, long Value, string Tags)>();
        var durations = new List<(double Seconds, string Tags)>();
        using var meter = new MeterListener();
        meter.InstrumentPublished = (instrument, owner) =>
        {
            if (instrument.Meter.Name == MessageDiagnostics.SourceName)
                owner.EnableMeasurementEvents(instrument);
        };
        static string Tags(ReadOnlySpan<KeyValuePair<string, object?>> tags) =>
            string.Join(",", tags.ToArray().OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => $"{t.Key}={t.Value}"));
        meter.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            counters.Add((instrument.Name, value, Tags(tags))));
        meter.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
        {
            if (instrument.Name == "astraflow.bus.duration" && instrument.Unit == "s")
                durations.Add((value, Tags(tags)));
        });
        meter.Start();

        await using var provider = new ServiceCollection().AddSingleton(new Log())
            .AddAstraFlowBus<string>(options => options.Delivery = new()
                { MaxAttempts = 2, ShouldRetry = e => e is TimeoutException })
            .AddAstraFlowConsumer<string, Flaky>().BuildServiceProvider(true);
        var bus = provider.GetRequiredService<IMessageBus<string>>();
        await bus.SendAsync(Delivery);
        await Assert.ThrowsAsync<InvalidOperationException>(() => bus.PublishAsync(Delivery));

        await using var routed = new ServiceCollection().AddSingleton(new Log()).AddAstraFlowBus<string>()
            .AddAstraFlowConsumer<string, Flaky>().AddScoped<IDeliveryFailureHandler<string>, Route>()
            .BuildServiceProvider(true);
        await routed.GetRequiredService<IMessageBus<string>>().ConsumeAsync(Delivery);

        const string sent = "operation=send,outcome=completed";
        const string failed = "operation=publish,outcome=failed";
        const string consumed = "operation=consume,outcome=completed";
        Assert.Equal([("astraflow.bus.retries", 1L, ""), ("astraflow.bus.operations", 1L, sent),
            ("astraflow.bus.operations", 1L, failed), ("astraflow.bus.routed", 1L, ""),
            ("astraflow.bus.operations", 1L, consumed)], counters);
        Assert.Equal([sent, failed, consumed], durations.Select(d => d.Tags));
        Assert.All(durations, d => Assert.True(double.IsFinite(d.Seconds) && d.Seconds >= 0));
        Assert.Equal([("bus.send", ActivityKind.Internal, "outcome=completed"),
            ("bus.publish", ActivityKind.Producer, "outcome=failed"),
            ("bus.consume", ActivityKind.Consumer, "outcome=completed")],
            spans.Select(s => (s.OperationName, s.Kind, Tags(s.TagObjects.ToArray()))));
        Assert.Equal(ActivityStatusCode.Error, spans[1].Status);
        Assert.All(spans, span =>
        {
            Assert.Null(span.StatusDescription);
            Assert.Empty(span.Events);
        });
    }

    private sealed class First(Log log) : IMessageConsumer<string>
    {
        public Task ConsumeAsync(MessageDelivery<string> delivery, CancellationToken cancellationToken)
        {
            Assert.Same(Delivery, delivery);
            log.Items.Add("first");
            return Task.CompletedTask;
        }
    }

    private sealed class Flaky(Log log) : IMessageConsumer<string>, IAsyncDisposable
    {
        public Task ConsumeAsync(MessageDelivery<string> delivery, CancellationToken cancellationToken)
        {
            Assert.Same(Delivery, delivery);
            if (!log.Items.Contains("failed"))
            {
                log.Items.Add("failed");
                throw new TimeoutException();
            }
            log.Items.Add("second");
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            log.Items.Add("disposed");
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Outer(Log log) : IMessageMiddleware<string>
    {
        public async Task InvokeAsync(MessageDelivery<string> delivery, int attempt, Func<Task> next, CancellationToken token)
        {
            log.Items.Add($"outer{attempt}");
            await next();
            log.Items.Add("done");
        }
    }

    private sealed class Inner(Log log) : IMessageMiddleware<string>
    {
        public Task InvokeAsync(MessageDelivery<string> delivery, int attempt, Func<Task> next, CancellationToken token)
        {
            log.Items.Add($"inner{attempt}");
            return next();
        }
    }

    [Fact]
    public async Task RetryCreatesFreshScopeAndDoesNotRepeatEarlierConsumers()
    {
        var log = new Log();
        var services = new ServiceCollection().AddSingleton(log)
            .AddAstraFlowBus<string>(options => options.Delivery = new()
                { MaxAttempts = 2, ShouldRetry = e => e is TimeoutException })
            .AddAstraFlowConsumer<string, First>().AddAstraFlowConsumer<string, Flaky>()
            .AddAstraFlowMiddleware<string, Outer>().AddAstraFlowMiddleware<string, Inner>();
        await using var provider = services.BuildServiceProvider(true);
        var bus = provider.GetRequiredService<IMessageBus<string>>();
        Assert.Same(bus, provider.GetRequiredService<IMessageConsumer<string>>());
        await Assert.ThrowsAsync<InvalidOperationException>(() => bus.SendAsync(Delivery));
        Assert.Empty(log.Items);
        await bus.ConsumeAsync(Delivery);
        Assert.Equal(["outer1", "inner1", "first", "done", "outer1", "inner1", "failed", "disposed",
            "outer2", "inner2", "second", "done", "disposed"], log.Items);
        Assert.Equal(new BusHealth(BusState.Running, 0, 0, 1, 1, 0, 1, 0), bus.Health);
    }

    private sealed class Route(Log log) : IDeliveryFailureHandler<string>
    {
        public Task<bool> HandleAsync(DeliveryFailure<string> failure, CancellationToken cancellationToken)
        {
            Assert.Same(Delivery, failure.Delivery);
            Assert.Equal(1, failure.Attempts);
            Assert.Equal(typeof(Flaky), failure.ConsumerType);
            Assert.IsType<TimeoutException>(failure.Error);
            log.Items.Add("routed");
            return Task.FromResult(true);
        }
    }

    [Fact]
    public async Task AcceptedFailureContinuesFanOutAfterScopeDisposal()
    {
        var log = new Log();
        await using var provider = new ServiceCollection().AddSingleton(log).AddAstraFlowBus<string>()
            .AddAstraFlowConsumer<string, Flaky>().AddAstraFlowConsumer<string, First>()
            .AddScoped<IDeliveryFailureHandler<string>, Route>().BuildServiceProvider(true);
        var bus = provider.GetRequiredService<IMessageBus<string>>();
        await bus.ConsumeAsync(Delivery);
        Assert.Equal(["failed", "disposed", "routed", "first"], log.Items);
        Assert.Equal(1, bus.Health.Routed);
    }

    [Fact]
    public async Task MissingRoutePropagatesAndStopsFanOut()
    {
        var log = new Log();
        await using var provider = new ServiceCollection().AddSingleton(log).AddAstraFlowBus<string>()
            .AddAstraFlowConsumer<string, Flaky>().AddAstraFlowConsumer<string, First>().BuildServiceProvider(true);
        var bus = provider.GetRequiredService<IMessageBus<string>>();
        await Assert.ThrowsAsync<TimeoutException>(() => bus.ConsumeAsync(Delivery));
        Assert.Equal(["failed", "disposed"], log.Items);
        Assert.Equal(1, bus.Health.Failed);
    }

    private sealed class Broken : IMessageMiddleware<string>
    {
        public async Task InvokeAsync(MessageDelivery<string> delivery, int attempt, Func<Task> next, CancellationToken token)
        {
            await next();
            await next();
        }
    }

    [Fact]
    public async Task DoubleNextCannotRepeatWork()
    {
        var log = new Log();
        await using var provider = new ServiceCollection().AddSingleton(log).AddAstraFlowBus<string>()
            .AddAstraFlowConsumer<string, First>().AddAstraFlowMiddleware<string, Broken>().BuildServiceProvider(true);
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.GetRequiredService<IMessageBus<string>>().SendAsync(Delivery));
        Assert.Equal(["first"], log.Items);
    }

    private sealed class Gate : IMessageConsumer<string>
    {
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Calls;
        public Task ConsumeAsync(MessageDelivery<string> delivery, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            return Release.Task.WaitAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task DrainIncludesWaitingWorkAndCancelledWaitDoesNotReopenAdmission()
    {
        var gate = new Gate();
        using var provider = new ServiceCollection().AddSingleton(gate).AddAstraFlowBus<string>(o => o.MaxConcurrency = 1)
            .AddAstraFlowConsumer<string, Gate>().BuildServiceProvider(true);
        var bus = provider.GetRequiredService<IMessageBus<string>>();
        using var stop = new CancellationTokenSource();
        var active = bus.SendAsync(Delivery);
        var waiting = bus.SendAsync(Delivery);
        var cancelled = bus.SendAsync(Delivery, stop.Token);
        var drain = bus.StopAsync(stop.Token);
        Assert.Equal(new BusHealth(BusState.Draining, 1, 2, 0, 0, 0, 0, 0), bus.Health);
        Assert.Equal(1, gate.Calls);
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => drain);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        await Assert.ThrowsAsync<InvalidOperationException>(() => bus.SendAsync(Delivery));
        await Assert.ThrowsAsync<InvalidOperationException>(() => bus.StartAsync());
        var complete = bus.StopAsync();
        gate.Release.SetResult();
        await Task.WhenAll(active, waiting, complete).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(new BusHealth(BusState.Stopped, 0, 0, 2, 0, 1, 0, 0), bus.Health);
        await bus.StartAsync();
        await bus.SendAsync(Delivery);
        Assert.Equal(3, gate.Calls);
    }

    private sealed class Forward(IMessageBus<string> bus) : IMessageConsumer<string>
    {
        public Task ConsumeAsync(MessageDelivery<string> delivery, CancellationToken cancellationToken) =>
            bus.PublishAsync(delivery, cancellationToken);
    }

    private sealed class Transport(Log log) : IMessagePublisher<string>, IAsyncDisposable
    {
        public Task PublishAsync(MessageDelivery<string> delivery, CancellationToken cancellationToken)
        {
            Assert.Same(Delivery, delivery);
            log.Items.Add("publish");
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            log.Items.Add("closed");
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public async Task ConsumerCanPublishViaFreshScopedTransportWithConcurrencyOfOne()
    {
        var log = new Log();
        await using var provider = new ServiceCollection().AddSingleton(log).AddAstraFlowBus<string>(o => o.MaxConcurrency = 1)
            .AddAstraFlowConsumer<string, Forward>().AddScoped<IMessagePublisher<string>, Transport>().BuildServiceProvider(true);
        var bus = provider.GetRequiredService<IMessageBus<string>>();
        await bus.SendAsync(Delivery).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(["publish", "closed"], log.Items);
        Assert.Equal(2, bus.Health.Completed);
    }

    private sealed class Recursive(IMessageBus<string> bus) : IMessageConsumer<string>
    {
        public Task ConsumeAsync(MessageDelivery<string> delivery, CancellationToken cancellationToken) =>
            bus.SendAsync(delivery, cancellationToken);
    }

    [Fact]
    public async Task SameLaneReentryFailsRatherThanDeadlocking()
    {
        using var provider = new ServiceCollection().AddAstraFlowBus<string>(o => o.MaxConcurrency = 1)
            .AddAstraFlowConsumer<string, Recursive>().BuildServiceProvider(true);
        var bus = provider.GetRequiredService<IMessageBus<string>>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => bus.SendAsync(Delivery).WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(0, bus.Health.InFlight);
    }

    [Fact]
    public async Task NoConsumerOrTransportFailsExplicitly()
    {
        using var provider = new ServiceCollection().AddAstraFlowBus<string>().BuildServiceProvider(true);
        var bus = provider.GetRequiredService<IMessageBus<string>>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => bus.SendAsync(Delivery));
        await Assert.ThrowsAsync<InvalidOperationException>(() => bus.ConsumeAsync(Delivery));
        await Assert.ThrowsAsync<InvalidOperationException>(() => bus.PublishAsync(Delivery));
    }

    [Fact]
    public void RejectsDuplicateAndInvalidRegistrations()
    {
        var services = new ServiceCollection();
        Assert.Throws<ArgumentOutOfRangeException>(() => services.AddAstraFlowBus<string>(o => o.MaxConcurrency = 0));
        Assert.Throws<ArgumentException>(() => services.AddAstraFlowBus<string>(o => o.Delivery = new() { MaxAttempts = 2 }));
        services.AddAstraFlowBus<string>().AddAstraFlowConsumer<string, First>();
        Assert.Throws<InvalidOperationException>(() => services.AddAstraFlowBus<string>());
        Assert.Throws<InvalidOperationException>(() => services.AddAstraFlowConsumer<string, First>());
    }
}

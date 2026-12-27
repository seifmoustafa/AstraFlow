using global::MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AstraFlow.Messaging.MassTransit.Tests;

public sealed record UserRegistered(Guid EventId);

public sealed class TransportTests
{
    [Fact]
    public async Task InMemoryTransportCarriesExplicitIdToScopedConsumer()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var delivered = new TaskCompletionSource<MessageDelivery<UserRegistered>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var services = new ServiceCollection();
        services.AddSingleton(delivered);
        services.AddScoped<IMessageConsumer<UserRegistered>, Recorder>();
        services.AddScoped<IMessagePublisher<UserRegistered>, MassTransitMessagePublisher<UserRegistered>>();
        services.AddMassTransit(registration =>
        {
            registration.AddConsumer<MassTransitMessageConsumer<UserRegistered>>();
            registration.UsingInMemory((context, bus) => bus.ConfigureEndpoints(context));
        });
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        var transport = provider.GetRequiredService<IBusControl>();

        await transport.StartAsync(timeout.Token);
        try
        {
            await using var scope = provider.CreateAsyncScope();
            var publisher = scope.ServiceProvider.GetRequiredService<IMessagePublisher<UserRegistered>>();
            var input = new MessageDelivery<UserRegistered>(Guid.NewGuid(), new(Guid.NewGuid()));
            await publisher.PublishAsync(input, timeout.Token);
            var output = await delivered.Task.WaitAsync(timeout.Token);
            Assert.Equal(input.MessageId, output.MessageId);
            Assert.Equal(input.Message.EventId, output.Message.EventId);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                publisher.PublishAsync(input, new CancellationToken(true)));
        }
        finally
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await transport.StopAsync(stop.Token);
        }
    }

    private sealed class Recorder(TaskCompletionSource<MessageDelivery<UserRegistered>> observed)
        : IMessageConsumer<UserRegistered>
    {
        public Task ConsumeAsync(MessageDelivery<UserRegistered> delivery, CancellationToken cancellationToken)
        {
            observed.TrySetResult(delivery);
            return Task.CompletedTask;
        }
    }
}

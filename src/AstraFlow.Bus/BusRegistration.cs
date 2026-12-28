using AstraFlow.Delivery;
using AstraFlow.Messaging;
using AstraFlow.Messaging.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AstraFlow.Bus;

/// <summary>A typed, process-local bus. Register a transport separately for outbound publication.</summary>
public interface IMessageBus<T> : IMessageConsumer<T>, IMessagePublisher<T> where T : class
{
    /// <summary>Returns local admission state and counters. This does not probe the transport.</summary>
    BusHealth Health { get; }

    /// <summary>Resumes a stopped bus. A bus starts running and cannot restart during a drain.</summary>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>Closes admission and waits for admitted work. Cancelling this wait leaves the drain active.</summary>
    Task StopAsync(CancellationToken cancellationToken = default);

    /// <summary>Dispatches locally. Exactly one consumer must be configured.</summary>
    Task SendAsync(MessageDelivery<T> delivery, CancellationToken cancellationToken = default);
}

/// <summary>A scoped local consumer stage. Await next at most once for each invocation.</summary>
public interface IMessageMiddleware<T> where T : class
{
    /// <summary>Wraps a single attempt. Returning without calling next accepts the delivery for this consumer.</summary>
    Task InvokeAsync(MessageDelivery<T> delivery, int attempt, Func<Task> next, CancellationToken cancellationToken);
}

/// <summary>Per-message-type settings captured during registration.</summary>
public sealed class BusOptions
{
    /// <summary>Maximum concurrent local operations. Outbound publication has a separate limit of the same size.</summary>
    public int MaxConcurrency { get; set; } = Environment.ProcessorCount;

    /// <summary>Retry settings for local consumers. Outbound transports own their retry decisions.</summary>
    public DeliveryPolicy Delivery { get; set; } = new();
}

internal sealed record ConsumerRegistration<T>(Type Type, Func<IServiceProvider, IMessageConsumer<T>> Resolve)
    where T : class;

/// <summary>Registers typed buses and their scoped components. Registration order defines execution order.</summary>
public static class BusRegistration
{
    /// <summary>
    /// Registers one running singleton and exposes it as the inbound consumer. Register one
    /// IMessagePublisher for outbound publication and optionally one IDeliveryFailureHandler.
    /// </summary>
    public static IServiceCollection AddAstraFlowBus<T>(this IServiceCollection services,
        Action<BusOptions>? configure = null) where T : class
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => !d.IsKeyedService &&
            (d.ServiceType == typeof(IMessageBus<T>) || d.ServiceType == typeof(IMessageConsumer<T>))))
            throw new InvalidOperationException("A bus or inbound consumer is already registered for this message type.");
        var options = new BusOptions();
        configure?.Invoke(options);
        var limit = options.MaxConcurrency;
        var delivery = options.Delivery;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        ArgumentNullException.ThrowIfNull(delivery);
        delivery.Validate();
        services.AddSingleton<IMessageBus<T>>(provider => new MessageBus<T>(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetServices<ConsumerRegistration<T>>().ToArray(), limit, delivery));
        return services.AddSingleton<IMessageConsumer<T>>(provider => provider.GetRequiredService<IMessageBus<T>>());
    }

    /// <summary>Registers one local consumer per implementation type. Preserves an existing concrete service factory.</summary>
    public static IServiceCollection AddAstraFlowConsumer<T, TConsumer>(this IServiceCollection services)
        where T : class where TConsumer : class, IMessageConsumer<T>
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => !d.IsKeyedService && d.ImplementationInstance is ConsumerRegistration<T> c &&
            c.Type == typeof(TConsumer)))
            throw new InvalidOperationException("The consumer is already registered on this bus.");
        services.TryAddScoped<TConsumer>();
        return services.AddSingleton(new ConsumerRegistration<T>(typeof(TConsumer),
            provider => provider.GetRequiredService<TConsumer>()));
    }

    /// <summary>Registers a scoped middleware stage. The first registered stage runs outermost.</summary>
    public static IServiceCollection AddAstraFlowMiddleware<T, TMiddleware>(this IServiceCollection services)
        where T : class where TMiddleware : class, IMessageMiddleware<T>
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddScoped<IMessageMiddleware<T>, TMiddleware>();
    }
}

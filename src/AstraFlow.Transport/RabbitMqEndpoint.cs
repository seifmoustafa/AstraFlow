using System.Text;

namespace AstraFlow.Transport;

/// <summary>Explicit, durable direct-exchange topology and receive limits for a single message contract.</summary>
public sealed class RabbitMqEndpoint
{
    /// <summary>Declares one queue and binding. Use a dedicated queue and routing key per contract.</summary>
    public RabbitMqEndpoint(string exchange, string queue, string routingKey)
    {
        Exchange = Check(exchange, nameof(exchange));
        Queue = Check(queue, nameof(queue));
        RoutingKey = Check(routingKey, nameof(routingKey));
        DeadLetterQueue = queue + ".error";
    }

    /// <summary>The durable direct exchange.</summary>
    public string Exchange { get; }
    /// <summary>The durable queue. Competing workers share this name.</summary>
    public string Queue { get; }
    /// <summary>The exact binding key for publishing and consuming.</summary>
    public string RoutingKey { get; }
    /// <summary>Destination for confirmed copies of failed deliveries. Defaults to the queue name plus .error.</summary>
    public string DeadLetterQueue { get; init; }
    /// <summary>Explicit wire identifier for matching contracts across applications. Defaults to the full CLR type name.</summary>
    public string? ContractName { get; init; }
    /// <summary>Maximum outstanding, unacknowledged deliveries per consumer.</summary>
    public ushort PrefetchCount { get; init; } = 16;
    /// <summary>Maximum number of concurrent callbacks. Must be between one and the prefetch count.</summary>
    public ushort Concurrency { get; init; } = 1;
    /// <summary>Maximum local consumer attempts per broker delivery. One disables local retries.</summary>
    public int MaxAttempts { get; init; } = 1;
    /// <summary>Delay between local attempts. The default is one second.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(1);
    /// <summary>Maximum encoded JSON size in bytes. This does not replace broker frame and message limits.</summary>
    public int MaxBodyBytes { get; init; } = 1_048_576;

    internal string Validate<T>()
    {
        Check(DeadLetterQueue, nameof(DeadLetterQueue));
        if (DeadLetterQueue == Queue) throw new ArgumentException("Quarantine requires a separate queue.", nameof(DeadLetterQueue));
        ArgumentOutOfRangeException.ThrowIfZero(PrefetchCount);
        ArgumentOutOfRangeException.ThrowIfZero(Concurrency);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Concurrency, PrefetchCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxAttempts);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxBodyBytes);
        if (RetryDelay < TimeSpan.Zero || RetryDelay > TimeSpan.FromDays(1))
            throw new ArgumentOutOfRangeException(nameof(RetryDelay));
        return Check(ContractName ?? typeof(T).FullName ?? typeof(T).Name, nameof(ContractName));
    }

    private static string Check(string value, string argument)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, argument);
        if (value.StartsWith("amq.", StringComparison.OrdinalIgnoreCase) || value.Any(char.IsControl) ||
            Encoding.UTF8.GetByteCount(value) > 255)
            throw new ArgumentException("Use an unreserved AMQP name of at most 255 UTF-8 bytes.", argument);
        return value;
    }
}

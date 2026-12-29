using System.Text;

namespace AstraFlow.Transport;

/// <summary>How a durable exchange selects destination queues.</summary>
public enum RabbitMqExchangeKind
{
    /// <summary>Match the binding key exactly.</summary>
    Direct,
    /// <summary>Match dot-separated words using single-word and multi-word wildcards.</summary>
    Topic,
    /// <summary>Deliver to every bound queue regardless of the routing key.</summary>
    Fanout
}

/// <summary>Explicit, durable topology and receive limits for a single message contract.</summary>
public sealed class RabbitMqEndpoint
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    /// <summary>Declares one queue and binding. Use a dedicated queue and routing key per contract.</summary>
    public RabbitMqEndpoint(string exchange, string queue, string routingKey)
    {
        Exchange = Check(exchange, nameof(exchange));
        Queue = Check(queue, nameof(queue));
        RoutingKey = Check(routingKey, nameof(routingKey));
        DeadLetterQueue = queue + ".error";
    }

    /// <summary>The durable exchange.</summary>
    public string Exchange { get; }
    /// <summary>The durable queue. Competing workers share this name.</summary>
    public string Queue { get; }
    /// <summary>The key used for publishing. Also the default binding for direct and topic exchanges.</summary>
    public string RoutingKey { get; }
    /// <summary>Routing strategy. Defaults to direct matching.</summary>
    public RabbitMqExchangeKind ExchangeKind { get; init; }
    /// <summary>Optional subscription key. Topic bindings support * for one word and # for zero or more.</summary>
    public string? BindingKey { get; init; }
    /// <summary>Explicitly declare quorum work and quarantine queues. Otherwise use the broker default.</summary>
    public bool UseQuorumQueues { get; init; }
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
        if (!Enum.IsDefined(ExchangeKind)) throw new ArgumentOutOfRangeException(nameof(ExchangeKind));
        if (BindingKey is not null)
        {
            Check(BindingKey, nameof(BindingKey));
            if (ExchangeKind == RabbitMqExchangeKind.Fanout)
                throw new ArgumentException("Fanout exchanges do not select by binding key.", nameof(BindingKey));
        }
        if (ExchangeKind == RabbitMqExchangeKind.Topic)
        {
            ValidateTopic(RoutingKey, nameof(RoutingKey), false);
            if (BindingKey is not null) ValidateTopic(BindingKey, nameof(BindingKey), true);
        }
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

    private static void ValidateTopic(string value, string argument, bool allowWildcards)
    {
        foreach (var word in value.Split('.'))
        {
            if (allowWildcards && word is "*" or "#") continue;
            if (word.Length == 0 || word.Contains('*') || word.Contains('#'))
                throw new ArgumentException("Expected topic words separated by dots. Only bindings accept wildcard words.", argument);
        }
    }

    private static string Check(string value, string argument)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, argument);
        try
        {
            if (value.Length <= 255 && !value.StartsWith("amq.", StringComparison.OrdinalIgnoreCase) &&
                !value.Any(char.IsControl) && Utf8.GetByteCount(value) <= 255)
                return value;
        }
        catch (EncoderFallbackException)
        {
            throw new ArgumentException("Use well-formed Unicode for AMQP names.", argument);
        }
        throw new ArgumentException("Use an unreserved AMQP name of at most 255 UTF-8 bytes.", argument);
    }
}

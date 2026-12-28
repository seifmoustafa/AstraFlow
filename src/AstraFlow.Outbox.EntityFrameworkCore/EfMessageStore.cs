using Microsoft.EntityFrameworkCore;

namespace AstraFlow.Outbox.EntityFrameworkCore;

/// <summary>Optional snapshot model independent of the existing per-row outbox and inbox tables.</summary>
public static class MessageStoreModel
{
    /// <summary>Maps one versioned snapshot per trusted partition. The application owns migrations.</summary>
    public static ModelBuilder AddAstraFlowMessageStore(this ModelBuilder model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var row = model.Entity<PartitionSnapshot>();
        row.ToTable("AstraFlowMessageStore");
        row.HasKey(value => value.Partition);
        row.Property(value => value.Partition).HasMaxLength(150).ValueGeneratedNever();
        row.Property(value => value.Revision).IsConcurrencyToken();
        return model;
    }
}

/// <summary>Durable state, receipts and scheduled messages in one relational partition.</summary>
public sealed class EfMessageStore<TContext, T> : DurableMessageStore<T> where TContext : DbContext where T : class
{
    /// <summary>Uses fresh contexts with the AddAstraFlowMessageStore model and a trusted partition name.</summary>
    public EfMessageStore(IDbContextFactory<TContext> factory, string partition, TimeProvider? clock = null)
        : base(new EfSnapshots<TContext>(factory, partition), clock) { }
}

internal sealed class PartitionSnapshot
{
    public string Partition { get; set; } = null!;
    public Guid Revision { get; set; }
    public byte[] Content { get; set; } = null!;
}

internal sealed class EfSnapshots<TContext> : ISnapshotStore where TContext : DbContext
{
    private readonly IDbContextFactory<TContext> factory;
    private readonly string partition;

    internal EfSnapshots(IDbContextFactory<TContext> factory, string partition)
    {
        this.factory = factory ?? throw new ArgumentNullException(nameof(factory));
        ArgumentException.ThrowIfNullOrWhiteSpace(partition);
        if (partition.Length > 150) throw new ArgumentOutOfRangeException(nameof(partition));
        this.partition = partition;
    }

    public async Task<StoreSnapshot?> LoadAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.Set<PartitionSnapshot>().AsNoTracking().SingleOrDefaultAsync(
            value => value.Partition == partition, cancellationToken).ConfigureAwait(false);
        if (row is null) return null;
        if (row.Partition != partition) throw new InvalidOperationException("Partition collation conflict.");
        return new(row.Revision, row.Content);
    }

    public async Task<bool> TryReplaceAsync(Guid expectedRevision, StoreSnapshot next, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var row = new PartitionSnapshot { Partition = partition, Revision = next.Revision, Content = next.Content };
        if (expectedRevision == Guid.Empty)
            db.Set<PartitionSnapshot>().Add(row);
        else
            db.Set<PartitionSnapshot>().Update(row).Property(value => value.Revision).OriginalValue = expectedRevision;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateConcurrencyException) { return false; }
        catch (DbUpdateException) when (expectedRevision == Guid.Empty)
        {
            var winner = await LoadAsync(cancellationToken).ConfigureAwait(false);
            if (winner is null) throw;
            return winner.Revision == next.Revision;
        }
    }
}

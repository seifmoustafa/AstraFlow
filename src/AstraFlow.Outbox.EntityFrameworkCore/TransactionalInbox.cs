using Microsoft.EntityFrameworkCore;

namespace AstraFlow.Outbox.EntityFrameworkCore;

/// <summary>Commits one receipt and its relational effects in the same transaction.</summary>
public sealed class TransactionalInbox<TContext> : ITransactionalInbox<TContext> where TContext : DbContext
{
    private readonly IDbContextFactory<TContext> factory;

    /// <summary>Creates an inbox backed by fresh relational contexts.</summary>
    public TransactionalInbox(IDbContextFactory<TContext> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        this.factory = factory;
    }

    /// <summary>
    /// Returns true after committing new work and false for a matching replay.
    /// A changed fingerprint is rejected. Use a trusted, canonical per-tenant, per-consumer partition.
    /// The callback must stage database changes only. A provider may retry the transaction.
    /// </summary>
    public async Task<bool> ExecuteAsync(string partition, Guid eventId, string fingerprint,
        Func<TContext, CancellationToken, Task> stageChanges, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(partition);
        if (partition.Length > 150) throw new ArgumentOutOfRangeException(nameof(partition));
        if (eventId == Guid.Empty) throw new ArgumentException("An event ID is required.", nameof(eventId));
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);
        if (fingerprint.Length > 256) throw new ArgumentOutOfRangeException(nameof(fingerprint));
        ArgumentNullException.ThrowIfNull(stageChanges);
        cancellationToken.ThrowIfCancellationRequested();

        await using var owner = await factory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var strategy = owner.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async token =>
        {
            await using var db = await factory.CreateDbContextAsync(token).ConfigureAwait(false);
            if (await IsReplayAsync(db, partition, eventId, fingerprint, token).ConfigureAwait(false))
                return false;

            await using var transaction = await db.Database.BeginTransactionAsync(token).ConfigureAwait(false);
            db.Set<InboxReceipt>().Add(new InboxReceipt
            {
                EventId = eventId, Partition = partition, Fingerprint = fingerprint, RecordedUtc = DateTime.UtcNow
            });
            try
            {
                // Win the unique key before invoking the callback. A competing transaction may have committed.
                await db.SaveChangesAsync(token).ConfigureAwait(false);
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                await using var check = await factory.CreateDbContextAsync(token).ConfigureAwait(false);
                if (await IsReplayAsync(check, partition, eventId, fingerprint, token).ConfigureAwait(false))
                    return false;
                throw;
            }

            await stageChanges(db, token).ConfigureAwait(false);
            await db.SaveChangesAsync(token).ConfigureAwait(false);
            await transaction.CommitAsync(token).ConfigureAwait(false);
            return true;
        }, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<bool> IsReplayAsync(TContext db, string partition, Guid id,
        string fingerprint, CancellationToken token)
    {
        var prior = await db.Set<InboxReceipt>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.Partition == partition && row.EventId == id, token)
            .ConfigureAwait(false);
        if (prior is null) return false;
        if (prior.Partition != partition || prior.Fingerprint != fingerprint)
            throw new InvalidOperationException("The event conflicts with a previously committed receipt.");
        return true;
    }
}

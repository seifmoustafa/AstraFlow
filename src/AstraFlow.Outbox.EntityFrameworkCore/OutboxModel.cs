using System.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace AstraFlow.Outbox.EntityFrameworkCore;

/// <summary>Maps inbox receipts and pending messages into an application-owned relational context.</summary>
public static class OutboxModel
{
    /// <summary>Adds both tables. The host owns migrations, indexes, retention and payload protection.</summary>
    public static ModelBuilder AddAstraFlowOutbox(this ModelBuilder model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var messages = model.Entity<OutboxRow>();
        messages.ToTable("AstraFlowOutbox");
        messages.HasKey(row => row.Id);
        messages.Property(row => row.Id).ValueGeneratedNever();
        messages.Property(row => row.Kind).HasMaxLength(150);
        messages.Property(row => row.TraceParent).HasMaxLength(55);
        messages.HasIndex(row => new { row.Quarantined, row.VisibleAt });
        var receipts = model.Entity<InboxReceipt>();
        receipts.ToTable("AstraFlowInbox");
        receipts.HasKey(row => new { row.Partition, row.EventId });
        receipts.Property(row => row.Partition).HasMaxLength(150);
        receipts.Property(row => row.Fingerprint).HasMaxLength(256);
        return model;
    }

    /// <summary>Stages a message in the current unit of work. Call SaveChanges with the business changes.</summary>
    public static void EnqueueMessage(this DbContext context, Guid messageId, string kind, byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (messageId == Guid.Empty) throw new ArgumentException("A message ID is required.", nameof(messageId));
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        if (kind.Length > 150) throw new ArgumentOutOfRangeException(nameof(kind));
        ArgumentNullException.ThrowIfNull(payload);
        var activity = Activity.Current;
        context.Set<OutboxRow>().Add(new OutboxRow
        {
            Id = messageId,
            // A zero timestamp would put every new message ahead of all due retries.
            VisibleAt = DateTime.UtcNow.Ticks,
            Lease = Guid.NewGuid(),
            Kind = kind,
            Payload = payload.ToArray(),
            TraceParent = activity?.IdFormat == ActivityIdFormat.W3C ? activity.Id : null
        });
    }
}

internal sealed class OutboxRow
{
    public Guid Id { get; set; }
    public string Kind { get; set; } = null!;
    public byte[] Payload { get; set; } = null!;
    public string? TraceParent { get; set; }
    public long VisibleAt { get; set; }
    public Guid Lease { get; set; }
    public int Failures { get; set; }
    public bool Quarantined { get; set; }
}

internal sealed class InboxReceipt
{
    public string Partition { get; set; } = null!;
    public Guid EventId { get; set; }
    public string Fingerprint { get; set; } = null!;
    public DateTime RecordedUtc { get; set; }
}

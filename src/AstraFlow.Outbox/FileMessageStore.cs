using System.Text.Json;

namespace AstraFlow.Outbox;

/// <summary>Small single-host partition on a local filesystem supporting exclusive file locks and atomic rename.</summary>
public sealed class FileMessageStore<T> : DurableMessageStore<T> where T : class
{
    /// <summary>Uses a host-controlled file path. Protect the containing directory and all local snapshots.</summary>
    public FileMessageStore(string path, TimeProvider? clock = null) : base(new FileSnapshots(path), clock) { }
}

internal sealed class FileSnapshots : ISnapshotStore
{
    private readonly string path;

    public FileSnapshots(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        this.path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(this.path)!);
    }

    public async Task<StoreSnapshot?> LoadAsync(CancellationToken cancellationToken)
    {
        // Windows can deny an overwrite while a reader still holds the destination open,
        // even with delete sharing. Close the reader before releasing the writer's lock.
        if (!OperatingSystem.IsWindows()) return await ReadAsync(cancellationToken).ConfigureAwait(false);
        await using var guard = await AcquireAsync(cancellationToken).ConfigureAwait(false);
        return await ReadAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<StoreSnapshot?> ReadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete, 4096, FileOptions.Asynchronous);
            return await JsonSerializer.DeserializeAsync<StoreSnapshot>(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false) ?? throw new InvalidDataException("Invalid message store snapshot.");
        }
        catch (FileNotFoundException) { return null; }
    }

    public async Task<bool> TryReplaceAsync(Guid expectedRevision, StoreSnapshot next, CancellationToken cancellationToken)
    {
        await using var guard = await AcquireAsync(cancellationToken).ConfigureAwait(false);
        var previous = await ReadAsync(cancellationToken).ConfigureAwait(false);
        if ((previous?.Revision ?? Guid.Empty) != expectedRevision) return false;
        var temp = path + ".new";
        try
        {
            await using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None,
                4096, FileOptions.Asynchronous))
            {
                await JsonSerializer.SerializeAsync(stream, next, cancellationToken: cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temp, path, overwrite: true);
            return true;
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private async Task<FileStream> AcquireAsync(CancellationToken token)
    {
        for (var attempt = 0; ; attempt++)
        {
            token.ThrowIfCancellationRequested();
            try { return new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (attempt < 100)
            {
                await Task.Delay(20, token).ConfigureAwait(false);
            }
        }
    }
}

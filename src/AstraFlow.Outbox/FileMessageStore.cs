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
        // even with delete sharing. Readers may overlap but must close before replacement.
        if (!OperatingSystem.IsWindows()) return await ReadAsync(cancellationToken).ConfigureAwait(false);
        await using var guard = await AcquireAsync(cancellationToken, shared: true).ConfigureAwait(false);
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
        // Signal writer intent before draining readers. Only the .lock handle protects
        // the snapshot. A leftover hint after power loss must never block progress.
        using var intent = OperatingSystem.IsWindows() ? SignalWriter() : null;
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

    private FileStream? SignalWriter()
    {
        var marker = path + ".gate";
        try
        {
            return new FileStream(marker, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (IOException error) when ((error.HResult & 0xffff) is 80 or 183)
        {
            // ERROR_FILE_EXISTS or ERROR_ALREADY_EXISTS. The other writer may already
            // have closed the marker by the time this exception reaches us.
            return null;
        }
    }

    private async Task<FileStream> AcquireAsync(CancellationToken token, bool shared = false)
    {
        for (var attempt = 0; ; attempt++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                if (shared && attempt < 3 && File.Exists(path + ".gate"))
                {
                    await Task.Delay(20, token).ConfigureAwait(false);
                    continue;
                }
                return new FileStream(path + ".lock", FileMode.OpenOrCreate,
                    shared ? FileAccess.Read : FileAccess.ReadWrite, shared ? FileShare.Read : FileShare.None);
            }
            catch (IOException) when (attempt < 100)
            {
                await Task.Delay(20, token).ConfigureAwait(false);
            }
        }
    }
}

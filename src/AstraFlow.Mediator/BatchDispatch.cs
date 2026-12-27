namespace AstraFlow.Mediator;

/// <summary>Sequential dispatch in the caller's scope, with one full pipeline per request.</summary>
public static class BatchDispatch
{
    /// <summary>
    /// Sends a finite batch in input order, stopping on cancellation or the first exception.
    /// Earlier effects are not rolled back. The host owns transaction boundaries.
    /// </summary>
    public static async Task<IReadOnlyList<TResponse>> SendBatchAsync<TResponse>(
        this ISender sender, IEnumerable<IRequest<TResponse>> requests, CancellationToken cancellationToken = default)
    {
        if (sender is null) throw new ArgumentNullException(nameof(sender));
        if (requests is null) throw new ArgumentNullException(nameof(requests));
        cancellationToken.ThrowIfCancellationRequested();
        var responses = new List<TResponse>();
        using var items = requests.GetEnumerator();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!items.MoveNext()) return responses;
            cancellationToken.ThrowIfCancellationRequested();
            var request = items.Current ?? throw new ArgumentException("A request cannot be null.", nameof(requests));
            responses.Add(await sender.Send(request, cancellationToken).ConfigureAwait(false));
        }
    }
}

using AstraFlow.Features;

public sealed record Input(string? Name);
public sealed record Output(bool Valid, string Name);

public sealed class Preview : IFeature<Input, Output>
{
    public Task<Output> ExecuteAsync(Input input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var name = input.Name?.Trim() ?? string.Empty;
        return Task.FromResult(new Output(name.Length is > 0 and <= 80, name));
    }
}

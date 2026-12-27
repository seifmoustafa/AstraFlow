namespace AstraFlow.Mapper.Conventions;

/// <summary>
/// Represents an optional input. The default struct means omitted. Construct an instance
/// with a value, including an explicit null for nullable members, to request an assignment.
/// </summary>
public readonly struct PatchValue<T>
{
    private readonly T value;

    /// <summary>Creates a present member.</summary>
    public PatchValue(T value)
    {
        this.value = value;
        IsPresent = true;
    }

    /// <summary>Gets whether this member was supplied.</summary>
    public bool IsPresent { get; }

    /// <summary>Gets the supplied value or throws for an omitted member.</summary>
    public T Value => IsPresent ? value : throw new InvalidOperationException("No value was supplied.");
}

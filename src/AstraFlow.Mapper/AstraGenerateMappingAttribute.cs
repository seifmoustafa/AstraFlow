namespace AstraFlow.Mapper;

/// <summary>Requests an executable, direct generated mapping for a static partial method.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class AstraGenerateMappingAttribute : Attribute
{
    /// <summary>
    /// Binds only the single accessible parameterized constructor. Additional properties keep
    /// their host-defined values. Required properties and ambiguous constructors are rejected.
    /// </summary>
    public bool ConstructorOnly { get; set; }
}

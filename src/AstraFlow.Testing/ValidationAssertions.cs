namespace AstraFlow.Testing;

/// <summary>
/// Framework-neutral assertions for grouped validation errors.
/// </summary>
public static class ValidationAssertions
{
    /// <summary>
    /// Asserts that exactly the expected properties have errors, using ordinal comparison.
    /// Empty message arrays are ignored. Failures report counts without property names or messages.
    /// </summary>
    public static IReadOnlyDictionary<string, string[]> ShouldContainOnlyValidationErrorsFor(
        this IReadOnlyDictionary<string, string[]> errors,
        params string[] propertyNames)
    {
        if (errors is null)
            throw new ArgumentNullException(nameof(errors));
        if (propertyNames is null)
            throw new ArgumentNullException(nameof(propertyNames));

        var expected = new HashSet<string>(propertyNames, StringComparer.Ordinal);
        if (expected.Contains(null!))
            throw new ArgumentException("Property names cannot be null.", nameof(propertyNames));

        var expectedCount = expected.Count;
        var unexpected = 0;
        foreach (var error in errors)
        {
            if (error.Value.Length != 0 && !expected.Remove(error.Key))
                unexpected++;
        }

        if (expected.Count != 0 || unexpected != 0)
            throw new AstraFlowAssertionException(
                $"Expected validation errors for {expectedCount} properties. Missing {expected.Count}, unexpected {unexpected}.");

        return errors;
    }

    /// <summary>
    /// Throws when the grouped validation errors do not include the supplied property.
    /// </summary>
    public static IReadOnlyDictionary<string, string[]> ShouldContainValidationErrorFor(
        this IReadOnlyDictionary<string, string[]> errors,
        string propertyName)
    {
        if (errors is null)
            throw new ArgumentNullException(nameof(errors));

        if (!errors.TryGetValue(propertyName, out var messages) || messages.Length == 0)
            throw new InvalidOperationException($"Expected a validation error for '{propertyName}'.");

        return errors;
    }

    /// <summary>
    /// Throws when the grouped validation errors include the supplied property.
    /// </summary>
    public static IReadOnlyDictionary<string, string[]> ShouldNotContainValidationErrorFor(
        this IReadOnlyDictionary<string, string[]> errors,
        string propertyName)
    {
        if (errors is null)
            throw new ArgumentNullException(nameof(errors));

        if (errors.TryGetValue(propertyName, out var messages) && messages.Length != 0)
            throw new InvalidOperationException($"Expected no validation error for '{propertyName}'.");

        return errors;
    }
}

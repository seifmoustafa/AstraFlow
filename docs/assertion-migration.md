# Migrating from AwesomeAssertions

`AstraFlow.Assertions` covers a deliberate subset of common fluent assertion patterns. It is not a drop-in replacement for the full AwesomeAssertions API; review compiler errors and behavior before changing a test.

The published 2.4.3 package includes the migration helpers below. It adds formatted overloads for boolean equality, null/presence, non-whitespace, negative containment, and dictionary-key assertions. The timed async-enumerable assertions remain a separate 2.5.0 candidate.

Install the latest verified package version in the test project:

```powershell
dotnet add package AstraFlow.Assertions --version 2.4.3
```

## Available in 2.4.2 and 2.4.3

| Pattern | AstraFlow call |
| --- | --- |
| `value.Should().BeTrue("context {0}", detail)` | `value.Should().BeTrue("context {0}", detail)` |
| `actual.Should().Be(expected, "context {0}", detail)` | `actual.Should().Be(expected, "context {0}", detail)` |
| `items.Should().BeEquivalentTo([first, second])` | `items.Should().BeEquivalentTo([first, second])` |
| `items.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering())` | `items.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering())` |
| `items.Should().NotEqual(first, second)` | `items.Should().NotEqual(first, second)` |
| `items.Should().NotBeOfType<ExpectedCollection>()` | `items.Should().NotBeOfType<ExpectedCollection>()` |
| `items.Should().NotBeAssignableTo<ExpectedCollection>()` | `items.Should().NotBeAssignableTo<ExpectedCollection>()` |
| `dictionary.Should().ContainKey(key).WhoseValue` | `dictionary.Should().ContainKey(key).WhoseValue` |
| `id.Should().NotBe(Guid.Empty)` | `id.Should().NotBe(Guid.Empty)` |
| `status.Should().BeOneOf(first, second)` | `status.Should().BeOneOf(first, second)` |
| `stream.Should().BeNull()` / `.NotBeNull()` | `stream.Should().BeNull()` / `.NotBeNull()` |
| `await action.Should().NotThrowAsync("context {0}", detail)` | `await action.Should().NotThrowAsync("context {0}", detail)` |
| `isEnabled.Should().Be(true, "feature {0} is configured", featureName)` | `isEnabled.Should().Be(true, "feature {0} is configured", featureName)` |
| `response.Should().NotBeNull("request {0} must return a response", requestName)` | `response.Should().NotBeNull("request {0} must return a response", requestName)` |
| `message.Should().NotBeNullOrWhiteSpace("field {0} is required", fieldName)` | `message.Should().NotBeNullOrWhiteSpace("field {0} is required", fieldName)` |
| `items.Should().NotContain(value, "the {0} must be omitted", marker)` | `items.Should().NotContain(value, "the {0} must be omitted", marker)` |
| `dictionary.Should().ContainKey(key, "the {0} handler is registered", name)` | `dictionary.Should().ContainKey(key, "the {0} handler is registered", name)` |

`BeOfType<T>()` keeps its existing contract and returns the typed value directly. Use `BeOfTypeAndWhich<T>()` or `BeAssignableToAndWhich<T>()` when migrated code needs an assertion result with `.Subject` or `.Which`.

## Timed async-enumerable assertions proposed for 2.5.0

The 2.5.0 candidate adds finite-time completion and expected-failure assertions for `IAsyncEnumerable<T>`. These operations enumerate once, forward caller cancellation to the enumerator, signal cancellation when the timeout expires, and observe late faults. A source that ignores cancellation may continue after the assertion returns.

```csharp
using AstraFlow.Assertions;

await events.Should().CompleteWithinAsync(TimeSpan.FromSeconds(1));
await events.Should().ThrowWithinAsync<InvalidOperationException>(TimeSpan.FromSeconds(1));
```

## Failure context and safe diagnostics

Reason strings are appended only when an assertion fails. Composite format placeholders use invariant formatting. Assertion failures do not render arbitrary values, so a reason should identify useful test context without placing secrets or payload data in the message.

`MatchRegex` requires a finite timeout. Keep that bound during migration:

```csharp
value.Should().MatchRegex(pattern, TimeSpan.FromSeconds(1));
```

## Exception type name collision

`AstraFlow.Assertions` and `AstraFlow.Testing` each expose an `AstraFlowAssertionException`. Tests importing both namespaces should qualify or alias the intended type:

```csharp
using AssertionFailure = global::AstraFlow.Assertions.AstraFlowAssertionException;
using TestingFailure = global::AstraFlow.Testing.AstraFlowAssertionException;

Assert.Throws<AssertionFailure>(() => value.Should().Be(expected));
```

The compatibility examples are compile-tested, but they do not establish full AwesomeAssertions API or behavioral parity. Use the [Assertions guide](assertions.md) for current package behavior and its limitations.

# API Reference

This reference describes the AstraFlow `2.4.x` API, the `2.5.0` and `2.6.0` releases, and relevant `2.3.0` history. It is written from the consumer point of view: what to call, when to call it, what happens, and what fails. Check exact package availability separately in [compatibility](compatibility.md).

For the 2.7.0 preview, use the [feature starter](feature-kit.md), [mapping](mapping-upgrades.md), [request policies](request-policies.md), [HTTP testing](http-testing.md) and [messaging](messaging.md) guides with matching candidate packages.

## Package Map

| Package | Namespace | Main Responsibility |
| --- | --- | --- |
| `AstraFlow.Contracts` | `AstraFlow.Mediator` | Shared request, notification, stream, sender, publisher, processor, and exception-flow contracts. |
| `AstraFlow.Mediator` | `AstraFlow.Mediator` | Request dispatch, void requests, stream requests, notifications, pipeline behaviors, processors, exception flow, handler scanning, and mediator options. |
| `AstraFlow.Mapper` | `AstraFlow.Mapper` | Explicit object mapping, mapping validation, projection registry, projection validation, and secure ID abstractions. |
| `AstraFlow.Mapper.EntityFrameworkCore` | `AstraFlow.Mapper.EntityFrameworkCore` | Optional EF Core projection translation validation helpers. |
| `AstraFlow.Diagnostics` | `AstraFlow.Diagnostics` | Framework-neutral diagnostics reporting for AstraFlow registrations and validation findings; the 2.5.0 adds partial flow manifests. |
| `AstraFlow.Security` | `AstraFlow.Security` | Shared sensitive-name classification and redaction policy primitives for secure DTO governance. |
| `AstraFlow.Testing` | `AstraFlow.Testing` | Framework-neutral fake dispatchers, harnesses, assertions, and test secure ID helpers. |
| `AstraFlow.Assertions` | `AstraFlow.Assertions` | Framework-neutral assertions for nullable and non-nullable values, XML structure/equivalency and reader cursor state, HTTP response metadata and text bodies, assembly metadata, type structure, standard event monitoring, strings, streams, sync/async sequences, dictionaries, exceptions, and async operations. |

## New in 2.6.0

- [Nullable assertions](assertions.md) add `BeOneOf(T[] expected, string? because, params object?[] becauseArgs)` and `NotBeOneOf(T[] unexpected, string? because, params object?[] becauseArgs)`. Both return the same assertion object. Enum failures display the value.
- [Convention maps](convention-mapping.md) add `AllowUnmappedSource<TMember>(Expression<Func<TSource, TMember>> sourceMember)`, returning the same mapping expression. The acknowledgement affects unused-source findings only.

## Assertions API (`2.6.0`)

`AstraFlow.Assertions` is for tests of any application. It is independent of AstraFlow runtime packages and test runners. The package was introduced in 2.4.0 and is published. Compatibility releases through 2.4.6 add the migration calls marked in [the AwesomeAssertions migration guide](assertion-migration.md); they do not claim full API parity.

| Type | Public methods | Semantics |
| --- | --- | --- |
| `AssertionExtensions` | `Should()` for objects, comparable structs, nullable value types, booleans, strings, GUIDs, streams, `Type`, `Assembly`, `HttpResponseMessage`, `XmlReader`, `XDocument`, `XElement`, sync sequences, `Action`, `Func<T>`, `Func<Task>`, `Func<Task<T>>`, and `TaskCompletionSource<T>`; `Should()` for non-generic `TaskCompletionSource` on `net8.0` and later and for `IAsyncEnumerable<T>` on `net8.0` and later; `ContainKey` for key-value-pair sequences | Creates a typed assertion object for the input; `Type` and `Assembly` return metadata assertions and nullable values preserve their underlying value type. Stream, XML reader, and HTTP metadata checks inspect state without reading content; explicit HTTP text checks read and buffer the body. Action and function forms support expected-exception checks. Async sequence and non-generic task-completion-source support are absent from `netstandard2.0`. |
| `AssertionScope` | `Check`, `CheckAsync`, `BeginScope`, `Dispose` | Collects assertion exceptions only from explicitly checked actions; nested scopes forward failures and outer disposal throws one aggregate. Each checked action stops at its first assertion failure; unrelated exceptions propagate. |
| `ObjectAssertions<T>` | `Subject`, `Which`, `And`, `Be`, `NotBe`, `BeOneOf`, `BeEquivalentTo`, `NotBeEquivalentTo`, `BeNull`, `NotBeNull`, `BeSameAs`, `NotBeSameAs`, `BeOfType<TExpected>`, `BeAssignableTo<TExpected>`, `BeOfTypeAndWhich<TExpected>`, `BeAssignableToAndWhich<TExpected>`, `NotBeOfType<TUnexpected>`, `NotBeAssignableTo<TUnexpected>`, comparisons and ranges | Equality uses `EqualityComparer<T>.Default`; `BeSameAs` and common equality/equivalency checks accept formatted context. The published 2.4.6 release adds formatted context to non-nullable `BeGreaterThanOrEqualTo`. Graph equivalency compares expected members across different shapes and accepts per-call options. Type-result helpers expose `Subject` and `Which` while preserving the direct-value return of `BeOfType<TExpected>()`. |
| `TypeAssertions` | `BeNull`, `NotBeNull`, `BeSealed`, `NotBeSealed`, `BeAbstract`, `NotBeAbstract`, `BeStatic`, `NotBeStatic`, `Implement`, `NotImplement`, `BeDerivedFrom`, `NotBeDerivedFrom`, `HaveProperty`, `NotHaveProperty`, `HaveMethod`, `NotHaveMethod`, `HaveConstructor`, `NotHaveConstructor`, `And`, `Subject` | Inspects public type metadata without invoking application members. Property and method names are exact; method and constructor overloads match exact parameter types and order. |
| `AssemblyAssertions` | `Reference`, `NotReference`, `HaveType`, `NotHaveType`, `And`, `Subject` | Checks reference boundaries by case-insensitive simple assembly name and type presence by case-sensitive reflection full name or runtime `Type` identity. It inspects metadata without loading referenced assemblies or creating types. |
| `EventMonitor` | `Watch`, `Watch<TEventArgs>`, `WatchPropertyChanged`, `OccurredEvents`, `Dispose` | Explicitly subscribes to standard event-handler delegates, captures a shared ordered event sequence, and detaches handlers in reverse order on disposal. Event remove failures are aggregated after all handlers are attempted. |
| `EventOccurrence` | `EventName`, `Sender`, `Arguments`, `Sequence` | Describes one observed event; assertion failures omit sender and argument values. |
| `EventMonitorAssertions` | `Raise`, `NotRaise`, `RaiseTimes`, `RaiseInOrder`, `RaisePropertyChange`, `NotRaisePropertyChange`, `RaisePropertyChangeFor`, `NotRaisePropertyChangeFor` | Checks a watched event's presence/count, the complete sequence of watched event names, and property-changed notifications. Names use ordinal matching; an empty property name is treated as affecting all properties; assertions for events not registered with the monitor throw `InvalidOperationException`. |
| `TypeAssertionResult<T>` | `Subject`, `Which`, `And` | Carries the typed subject for the additive `BeOfTypeAndWhich<T>()` and `BeAssignableToAndWhich<T>()` entry points. |
| `PropertyAssertionExtensions` / `PropertyAssertions<TProperty>` | `HaveProperty<TSubject,TProperty>`, `Which`, `Subject`, `And` | A typed instance-property expression selects a value from an object entry point for follow-on assertions. Nested paths are allowed; fields, indexers, static properties, and method calls are rejected. Getters run once and exceptions propagate unchanged. |
| `EquivalencyOptions` | `Excluding`, `ExcludingPath`, `IncludingPath`, `IncludingFields`, `IgnoringCollectionOrder`, `WithStrictOrdering`, `Using<T>`, `WithMaximumDepth` | Applies only to one equivalency assertion. Selected paths are case-insensitive, include ancestors, and compare the selected value structurally; a missing expected path throws `ArgumentException`. Public fields are opt-in and static fields are ignored; custom comparers, exclusions, ordering, and depth limits do not use global mutable state. |
| `NullableValueAssertions<T>` | `Which`, `BeNull`, `NotBeNull`, `HaveValue`, `NotHaveValue`, `Be`, `NotBe`, comparison methods, `BeInRange`, `BeOneOf`, `NotBeOneOf` | Keeps the underlying value type for `T?`; nullable-to-nullable `Be(T?)` uses `EqualityComparer<T?>.Default`, including null/null equality. Checks that require a present value fail when null. Comparison uses `Comparer<T>.Default` and inclusive ranges. `NotBeOneOf` succeeds for a null subject. Nullable enum values also support defined-member and flags checks. |
| `NullableNumericAssertionExtensions` | `BeApproximately`, `NotBeApproximately`, `BeNaN`, `NotBeNaN`, `BeFinite`, `BePositive`, `BeNegative` on supported nullable numeric types | Null subjects fail; tolerances are inclusive and nonnegative; floating-point NaN is neither positive nor negative and is not finite. |
| `NullableTemporalAssertionExtensions` | `BeBefore`, `BeAfter`, `BeCloseTo`, `HaveKind`, `HaveOffset`, `BePositive`, `BeNegative` for nullable temporal values; `DateOnly` and `TimeOnly` overloads on `net8.0` and later | Reuses the non-nullable temporal semantics; null subjects fail, precision remains inclusive, and DateTime kind is not converted. |
| `NullableGuidAssertionExtensions` | `BeEmpty`, `NotBeEmpty` | Requires a present GUID and omits GUID values from failure messages. |
| `StreamAssertions` | `Subject`, `BeNull`, `NotBeNull`, `BeReadable`, `NotBeReadable`, `BeWritable`, `NotBeWritable`, `BeReadOnly`, `NotBeReadOnly`, `BeWriteOnly`, `NotBeWriteOnly`, `BeSeekable`, `NotBeSeekable`, `HaveLength`, `NotHaveLength`, `HavePosition`, `NotHavePosition`, `HaveBufferSize`, `NotHaveBufferSize` (`net8.0`+), `BeAtBeginning`, `BeAtEnd` | Checks stream null state, capability modes, and seekable/buffered metadata without reading, seeking, modifying, or disposing the stream. Buffer-size checks require a `BufferedStream` and are not present in the `netstandard2.0` asset. Unsupported metadata and non-seekable subjects fail as assertions; unexpected I/O exceptions propagate. |
| `HttpResponseMessageAssertions` | `HaveStatusCode`, `NotHaveStatusCode`, `BeSuccessful`, `NotBeSuccessful`, `HaveResponseHeader`, `NotHaveResponseHeader`, `HaveResponseHeaderValue`, `NotHaveResponseHeaderValue`, `HaveContentHeader`, `NotHaveContentHeader`, `HaveContentHeaderValue`, `NotHaveContentHeaderValue`, `HaveContentAsync`, `NotHaveContentAsync`, `ContainContentAsync`, `NotContainContentAsync`, `And`, `Subject` | Status/header checks inspect metadata only; asynchronous body-text checks use ordinal comparisons and read/buffer content without disposing it. Failure output omits header values, body text, and request URI. |
| `XDocumentAssertions` | `HaveRoot`, `NotHaveRoot`, `HaveElement`, `NotHaveElement`, `BeEquivalentTo`, `NotBeEquivalentTo`, `And`, `Subject` | Checks root and direct-child names with unqualified strings or namespace-aware `XName` values; XML equivalency compares expanded names/attribute sets and ordered child nodes, ignoring prefix spelling, unused namespace declarations, and XML declarations. |
| `XElementAssertions` | `HaveElement`, `NotHaveElement`, `HaveAttribute`, `NotHaveAttribute`, `HaveAttributeWithValue`, `HaveValue`, `BeEquivalentTo`, `NotBeEquivalentTo`, `And`, `Subject` | Checks direct children, attribute names/values, exact text, and XML equivalency. Attribute order is ignored; child order is preserved. Text, attribute, and equivalency failures omit XML values. |
| `XmlReaderAssertions` | `HaveReadState`, `HaveNodeType`, `HaveDepth`, `HaveName`, `And`, `Subject` | Checks only the current cursor and never advances, closes, or disposes the reader. Names compare local name and namespace URI on element/end-element/attribute nodes; failure messages omit XML data. |
| `BooleanAssertions` | `BeTrue`, `BeFalse` | Checks a Boolean value directly; reason overloads support formatted failure context. |
| `StringAssertions` | `Be`, `BeOneOf`, `BeNull`, `BeEmpty`, `BeNullOrEmpty`, `NotBeNullOrEmpty`, `BeNullOrWhiteSpace`, `NotBeNullOrWhiteSpace`, `Contain`, `NotContain`, `StartWith`, `EndWith`, `MatchRegex` | Text comparisons are ordinal and failure output omits string contents. `BeEmpty` rejects null; use `BeNullOrEmpty` to accept either. Equality, empty-state, and prefix checks accept formatted failure context; regex matching retains its required finite timeout. |
| `CollectionAssertions<T>` | `BeEquivalentTo`, `NotBeEquivalentTo`, `BeEmpty`, `NotBeEmpty`, `HaveCount`, `BeSameAs`, `NotBeSameAs`, value/predicate/multiple-item `Contain`, value/predicate `NotContain`, `BeOfType<TExpected>`, `NotBeOfType<TUnexpected>`, `NotBeAssignableTo<TUnexpected>`, `Equal`, `NotEqual`, `ContainInOrder`, `ContainSingle`, `OnlyContain`, `And` | Null sequences fail; equality is ordered and uses `EqualityComparer<T>.Default`; `ContainInOrder` allows intervening items; predicate checks enumerate once per call. Collection equivalency accepts params/collection-expression inputs and `WithStrictOrdering()`. |
| `AsyncEnumerableAssertions<T>` | `BeEmptyAsync`, `NotBeEmptyAsync`, `HaveCountAsync`, value/predicate `ContainAsync` and `NotContainAsync`, `OnlyContainAsync`, `OnlyHaveUniqueItemsAsync`, `ContainEquivalentItemsAsync`, `HaveSameItemsAsync`, `ContainInOrderAsync`, `ContainConsecutiveAsync`, `ContainSingleAsync`, `AllSatisfyAsync`, `SatisfyRespectivelyAsync`, `EqualAsync`, `ThrowAsync<TException>`, `CompleteWithinAsync`, `NotCompleteWithinAsync`, `ThrowWithinAsync<TException>`, `NotThrowWithinAsync` (`net8.0` and later) | Uses one async enumerator and forwards cancellation tokens. Timed assertions bound the wait and signal cancellation; a non-cooperative producer may continue until it exits, and a later fault is observed. Producer exception messages and stream values are omitted from assertion failures. Full-traversal checks require finite sequences. |
| `DictionaryAssertions<TKey, TValue>` | `BeSameAs`, `NotBeSameAs`, `BeNull`, `NotBeNull`, `ContainKey`, `WhoseValue`, `NotContainKey`, `Contain`, `ContainValue`, `ContainKeys`, `NotContainKeys`, `ContainValues`, `NotContainValues`, `Equal`, `NotEqual`, `HaveCount`, `HaveSameCount`, `BeEmpty`, `NotBeEmpty`, `And` | Accepts mutable dictionaries and key-value-pair sequences, including read-only dictionary subjects. Chainable null checks inspect only the subject reference. `WhoseValue` exposes the value selected by the most recent successful `ContainKey`. Mapping equality ignores entry order; dictionary key lookups preserve the subject comparer, sequence lookups use default key equality, and failure messages omit key/value contents. |
| `GuidAssertions` | `BeEmpty`, `NotBeEmpty`, `Be`, `NotBe`, `BeOneOf` | GUID values are not included in failure messages; `NotBe` accepts formatted failure context. |
| `SingleItemAssertions<T>` | `Which`, `Subject`, `And` | Exposes the one item proven by `ContainSingle`. |
| `ActionAssertions` | `Throw<TException>`, `NotThrow` | Expected exception accepts the requested type or a derived type. `NotThrow` accepts formatted failure context. The result exposes `Which` and `Subject`, and supports `WithMessage` using ordinal `*` and `?` wildcards. |
| `ExceptionAssertions<TException>` | `Which`, `Subject`, `And`, `Message`, `BeOfType<TExpected>`, `BeAssignableTo<TExpected>`, generic and runtime-type `WithInnerException` / `WithInnerExceptionExactly`, `HaveInnerException`, `NotHaveInnerException`, `WithInnerExceptionMessage`, `Where`, `NotWhere` | Type checks distinguish exact runtime type from assignability. Inner-exception methods inspect one level and return assertions that can be chained to traverse deeper. Message failures omit message contents; predicates run once and exceptions thrown by predicates propagate. |
| `ArgumentExceptionAssertionExtensions` | `WithParameterName`, `NotHaveParameterName` on captured `ArgumentException` assertions and their async assertion tasks | Compares names ordinally while ignoring casing and omits expected and actual names from failures. Async overloads await exception capture and return the captured exception assertions. |
| `AsyncActionAssertions` | `ThrowAsync<TException>`, `NotThrowAsync`, `CompleteWithinAsync`, `NotCompleteWithinAsync` | Awaits the operation with `ConfigureAwait(false)` and checks exception type or finite timeout behavior. `NotThrowAsync` accepts formatted failure context. Timeout cancellation stops only the assertion wait; the operation continues. |
| `FunctionAssertions<TResult>` | `Throw<TException>`, `NotThrow` | Checks synchronous functions that return values. |
| `AsyncFunctionAssertions<TResult>` | `ThrowAsync<TException>`, `NotThrowAsync`, `CompleteWithinAsync`, `NotCompleteWithinAsync` | Checks asynchronous functions that return values; `NotThrowAsync` accepts formatted failure context. Completion-within returns the function result, while non-completion-within preserves the assertion wrapper. Timeout cancellation stops only the assertion wait. |
| `TaskCompletionSourceAssertions<TResult>` | `Subject`, `And`, `CompleteWithinAsync`, `NotCompleteWithinAsync` | Observes an existing generic source task; timed completion returns its result, and cancellation stops only the wait. |
| `TaskCompletionSourceAssertions` (`net8.0`+) | `Subject`, `And`, `CompleteWithinAsync`, `NotCompleteWithinAsync` | Observes an existing non-generic source task; task failures propagate and cancellation stops only the wait. |
| `ExecutionTimeAssertionExtensions` | `ExecutionTime` for `Action`; `ExecutionTimeAsync` for `Func<Task>` and `Func<Task<TResult>>`; `ExecutionTimeOf` for `T` and `Action<T>`; `ExecutionTimeOfAsync` for `T` and `Func<T, Task>`/`Func<T, Task<TResult>>` | Runs each operation once and returns its elapsed `TimeSpan`; async overloads await completion. Async function results are discarded; null subjects/delegates are rejected before invocation, and delegate exceptions propagate unchanged. |
| `ExceptionAssertionExtensions` | `WithMessage` on captured exceptions and awaited async exception assertions | Applies an ordinal, case-sensitive `*` / `?` wildcard match; failure output omits the exception message. |
| `AstraFlowAssertionException` | `Message` (inherited) | Test-runner-neutral failure signal with safe, deterministic wording. |

For supported operations and current exclusions, see the [Assertions guide](assertions.md).
| `AstraFlow.Analyzers` | `AstraFlow.Analyzers` | Roslyn analyzer descriptors, stable rule IDs, severity metadata, and build-time diagnostics infrastructure. |
| `AstraFlow.Generators` | `AstraFlow.Generators` | Source generators for mediator component registration, mapper/projection metadata, and opt-in executable typed mappings. |
| `AstraFlow` | `AstraFlow` | Convenience registration for mediator and mapper together. |

## Analyzer Types

| Type | Kind | Purpose | Consumer Implements? |
| --- | --- | --- | --- |
| `AstraFlowAnalyzerFoundationAnalyzer` | Roslyn analyzer | Exposes the analyzer descriptor catalog and reports mediator, mapper, and projection diagnostics for the `1.8.x` analyzer lane. | No. The compiler loads it from the analyzer package. |
| `AstraFlowAnalyzerRuleIds` | Static class | Holds stable analyzer rule ID constants. | No. |
| `AstraFlowAnalyzerCategories` | Static class | Holds analyzer diagnostic category constants. | No. |
| `AstraFlowAnalyzerRuleSeverity` | Enum | Describes AstraFlow analyzer severity policy: `Info`, `Warning`, and `Error`. | No. |
| `AstraFlowAnalyzerRule` | Record | Describes rule ID, title, category, severity, default enabled state, documentation anchor, and Roslyn descriptor. | No. |
| `AstraFlowAnalyzerRules` | Static class | Central descriptor catalog for analyzer tests, docs, and future tooling. | No. |

The `2.3.0` source intentionally keeps analyzers source-only and code-fix-free. Source generator work lives in the separate `AstraFlow.Generators` package.

## Executable Generated Mapping

| API | Kind | Behavior | Failure cases |
| --- | --- | --- | --- |
| `AstraGenerateMappingAttribute` | Method attribute | Opts one public or internal static partial method into generated direct mapping. The method must have exactly one required, by-value, non-`params`, non-`scoped` parameter. | Unsupported method/member shapes, duplicate source/destination pairs, unsafe nullability, and sensitive-name matches report `AFM001`. The generator package must be referenced for the method implementation. |

Reference `AstraFlow.Mapper` and `AstraFlow.Generators`, then declare an explicit partial method:

```csharp
public static partial class CustomerMaps
{
    [AstraGenerateMapping]
    public static partial CustomerDto ToDto(Customer source);
}
```

The `2.4.0` release extends direct typed mappings to inherited source properties, safe nullable scalar flow, `Guid`/date values, positional records, primary constructors, and public init-only destination properties. Existing collection projection remains limited to documented shallow shapes. Unsupported or ambiguous declarations produce `AFM001` and no generated mapping; they do not fall back to `IMapper` or convention mapping. Sensitive-name matches remain blocked. These expansions are opt-in per mapping method. The generated method does not register or replace runtime mapper rules. See [Generators](generators.md) for constraints and security limitations.

## Security Types

| Type | Kind | Purpose | Consumer Implements? |
| --- | --- | --- | --- |
| `AstraFlowSensitiveDataPolicy` | Class | Classifies member, parameter, diagnostic field, and telemetry tag names using the shared AstraFlow sensitive-name taxonomy. | No, instantiate or configure it. |
| `AstraFlowRedactionPolicy` | Class | Redacts values when the associated name is classified as sensitive. | No, instantiate or pass into integrations. |

## Security Methods And Properties

| API | Signature | What Happens | Important Notes |
| --- | --- | --- | --- |
| `AstraFlowSensitiveDataPolicy.DefaultSensitiveNameFragments` | `IReadOnlyList<string>` | Returns the default fragments used by security-aware packages. | Includes password, secret, token, API key, access key, private key, secret key, credential, connection string, hash, salt, and recovery code shapes. |
| `AstraFlowSensitiveDataPolicy.IsSensitiveName` | `bool IsSensitiveName(string? name)` | Returns true when a name matches the configured sensitive taxonomy. | Compares normalized names and ignores underscores, dashes, dots, and spaces. |
| `AstraFlowSensitiveDataPolicy.NormalizeName` | `string NormalizeName(string name)` | Normalizes a name for comparison. | Throws `ArgumentNullException` when `name` is null. |
| `AstraFlowRedactionPolicy.RedactValue` | `string RedactValue(string? name, string? value)` | Returns `[redacted]` for sensitive names, otherwise returns the original value or an empty string for null. | Does not inspect object payloads. Redaction is based on the associated field/tag/member name. |

## Registration APIs

| API | Signature | What It Registers | Failure Cases |
| --- | --- | --- | --- |
| `AddAstraFlowMediator` | `IServiceCollection AddAstraFlowMediator(this IServiceCollection services, params Type[] assemblyMarkerTypes)` | Logging, notification options, scoped `IMediator`, scoped `ISender`, scoped `IStreamSender`, scoped `IPublisher`, closed request handlers, stream request handlers, and notification handlers from marker assemblies. | Throws `ArgumentNullException` when `services` is null. Throws for duplicate request handlers discovered during scanning. |
| `AddAstraFlowMediator` | `IServiceCollection AddAstraFlowMediator(this IServiceCollection services, bool validateRequestCoverage, params Type[] assemblyMarkerTypes)` | Same as above, with optional request and stream coverage validation. | When validation is true, throws if a concrete scanned request has no handler or implements multiple request contracts. |
| `AddAstraFlowMediator` | `IServiceCollection AddAstraFlowMediator(this IServiceCollection services, Action<AstraFlowMediatorBuilder> configure, params Type[] assemblyMarkerTypes)` | Same as above, then applies explicit builder registrations for behaviors, stream behaviors, processors, and exception flow. | Throws `ArgumentNullException` when `configure` is null. |
| `AddAstraFlowGeneratedMediatorRegistrations` | `IServiceCollection AddAstraFlowGeneratedMediatorRegistrations(this IServiceCollection services)` | Closed request handlers, notification handlers, stream handlers, processors, exception actions, and exception handlers discovered at compile time. | Throws `ArgumentNullException` when `services` is null. |
| `AddAstraFlowMapper` | `IServiceCollection AddAstraFlowMapper(this IServiceCollection services, params Type[] assemblyMarkerTypes)` | Mapper options, scoped `SecureIdMapper`, scoped `IMapper`, scoped `IObjectMappingValidator`, scoped `IProjectionRegistry`, scoped `IProjectionValidator`, startup validator hosted service, mapping rules, and projections from marker assemblies. | Throws `ArgumentNullException` when `services` is null. Startup validation may later throw mapping or strict projection catalog errors. |
| `AddAstraFlowMapper` | `IServiceCollection AddAstraFlowMapper(this IServiceCollection services, IEnumerable<Type> assemblyMarkerTypes, Action<MappingOptions>? configure = null)` | Same as above, with options configuration. | Throws `ArgumentNullException` when `services` or marker collection is null. |
| `AddAstraFlowGeneratedMapperMetadata` | `IServiceCollection AddAstraFlowGeneratedMapperMetadata(this IServiceCollection services)` | Generated `IGeneratedMapperMetadataProvider` for mapping rule and projection metadata discovered at compile time. | Throws `ArgumentNullException` when `services` is null. |
| `AddAstraFlowDiagnostics` | `IServiceCollection AddAstraFlowDiagnostics(this IServiceCollection services, Action<AstraFlowDiagnosticsOptions>? configure = null)` | Diagnostics options, a captured service descriptor snapshot, and `IAstraFlowDiagnosticsReporter`. | Throws `ArgumentNullException` when `services` is null. Call after core AstraFlow registration for a complete report. |
| `AddAstraFlow` | `IServiceCollection AddAstraFlow(this IServiceCollection services, bool validateRequestCoverage = false, params Type[] assemblyMarkerTypes)` | Calls mediator and mapper registration using the same marker assemblies. | Same failure cases as mediator and mapper registration. |

Marker types are used only to find assemblies. Passing `typeof(Program)` scans the assembly containing `Program`. Passing `typeof(SomeHandler)` scans the assembly containing that handler. Null marker entries are ignored by mediator and mapper registration.

## Mediator Types

| Type | Kind | Purpose | Consumer Implements? |
| --- | --- | --- | --- |
| `IRequest` | Interface | Marks a command/query/request with no response value. | Yes, usually on records. |
| `IRequest<TResponse>` | Interface | Marks a command/query/request and declares its response type. | Yes, usually on records. |
| `IRequestHandler<TRequest>` | Interface | Handles exactly one void request shape. | Yes. |
| `IRequestHandler<TRequest, TResponse>` | Interface | Handles exactly one request shape and returns the response. | Yes. |
| `ISender` | Interface | Sends requests only. | No, inject it. |
| `IStreamSender` | Interface | Sends stream requests only. | No, inject it. |
| `IPublisher` | Interface | Publishes notifications only. | No, inject it. |
| `IMediator` | Interface | Combines `ISender`, `IStreamSender`, and `IPublisher`. | No, inject it only when multiple roles are needed. |
| `IStreamRequest<TResponse>` | Interface | Marks a request that returns an async stream. | Yes, usually on records. |
| `IStreamRequestHandler<TRequest, TResponse>` | Interface | Handles one stream request shape. | Yes. |
| `INotification` | Interface | Marks an in-process event/notification. | Yes, usually on records. |
| `INotificationHandler<TNotification>` | Interface | Handles a notification. Multiple handlers are allowed. | Yes. |
| `IPipelineBehavior<TRequest, TResponse>` | Interface | Wraps request handling with cross-cutting logic. | Yes, when needed. |
| `IRequestPipelineBehavior<TRequest>` | Interface | Wraps void request handling with cross-cutting logic. | Yes, when needed. |
| `IStreamPipelineBehavior<TRequest, TResponse>` | Interface | Wraps stream request handling with cross-cutting logic. | Yes, when needed. |
| `RequestHandlerDelegate<TResponse>` | Delegate | Represents the next request pipeline step. | Used by pipeline behaviors. |
| `NotificationPublishOptions` | Class | Configures notification failure handling. | Configure through options. |
| `NotificationFailurePolicy` | Enum | Selects fail-fast, continue, or aggregate failure behavior. | Use in options. |
| `NotificationPublishStrategy` | Enum | Selects sequential, parallel, or bounded-parallel notification scheduling. | Use in options. |
| `MediatorOptions` | Class | Application composition helper for mediator coverage preference. | Optional; v1 registration accepts the flag directly. |

## Mediator Methods

| API | Signature | What Happens | Important Notes |
| --- | --- | --- | --- |
| `ISender.Send` | `Task Send(IRequest request, CancellationToken cancellationToken = default)` | Resolves a cached runtime delegate, validates the request contract, resolves exactly one void handler, wraps it with void behaviors, and completes. | Throws for null request, missing handler, duplicate handlers, or ambiguous request contracts. |
| `ISender.Send<TResponse>` | `Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)` | Resolves a cached runtime delegate, validates the request contract, resolves exactly one handler, wraps it with behaviors, and returns the handler result. | Throws for null request, missing handler, duplicate handlers, or request types with multiple `IRequest<T>` contracts. |
| `ISender.Send` | `Task<object?> Send(object request, CancellationToken cancellationToken = default)` | Same dispatch path as typed send, but the request type is discovered at runtime. | The object must implement exactly one void or response request contract. Void requests return `null`. |
| `IRequestHandler.Handle` | `Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken)` | Runs the application request logic. | The handler is resolved from the active DI scope. |
| `IPipelineBehavior.Handle` | `Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)` | Runs before and/or after the next behavior or handler. | A behavior can short-circuit by returning without calling `next`. |
| `IStreamSender.CreateStream` | `IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default)` | Resolves exactly one stream handler, wraps it with stream behaviors, and returns the stream. | Stream requests must be sent through stream APIs, not `Send`. |
| `IPublisher.Publish<TNotification>` | `Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default) where TNotification : INotification` | Resolves all handlers for the notification type and runs them sequentially. | Zero handlers is valid and completes successfully. |
| `IPublisher.Publish` | `Task Publish(object notification, CancellationToken cancellationToken = default)` | Validates the object implements `INotification`, then publishes through the typed path. | Throws when the object is not an `INotification`. |
| `INotificationHandler.Handle` | `Task Handle(TNotification notification, CancellationToken cancellationToken)` | Runs side-effect handling for a notification. | Exceptions are handled according to `NotificationFailurePolicy`. |

## Notification Failure Policies

| Policy | Value | Behavior | Use When |
| --- | --- | --- | --- |
| `FailFast` | `0` | Stops at the first failing handler and rethrows that exception. | The default. Use when later handlers should not run after a failure. |
| `Continue` | `1` | Logs handler exceptions and continues with remaining handlers. Does not throw after publish completes. | Use when notification handlers are best-effort side effects. |
| `Aggregate` | `2` | Runs all handlers, logs failures, then throws one `AggregateException` if any failed. | Use when every handler should be attempted but callers must know that failures occurred. |

## Notification Publish Strategies

| Strategy | Value | Behavior | Use When |
| --- | --- | --- | --- |
| `Sequential` | `0` | Runs handlers one at a time in DI registration order. | The default and safest strategy. |
| `Parallel` | `1` | Runs all handlers concurrently. | Use only when handlers do not rely on order or shared mutable scoped state. |
| `BoundedParallel` | `2` | Runs handlers concurrently behind `MaxDegreeOfParallelism`. | Use for many independent side effects when unbounded fan-out is too aggressive. |

## Mapper Types

| Type | Kind | Purpose | Consumer Implements? |
| --- | --- | --- | --- |
| `IMapper` | Interface | Maps objects through explicit rules. | No, inject it. |
| `IObjectMappingRule` | Interface | Owns source-to-destination mapping behavior. | Yes. |
| `IDeclaredObjectMappingRule` | Interface | Adds a declared mapping catalog to a rule. | Yes, recommended for production. |
| `ObjectMappingPair` | Record struct | Identifies one source/destination mapping pair. | Use in declared rules. |
| `IObjectMappingValidator` | Interface | Validates mapping catalog consistency. | No, inject or use in tests. |
| `MappingOptions` | Class | Controls mapper validation behavior. | Configure through options. |
| `IMappingPlanProvider` | Interface | Exposes deterministic mapping plans for diagnostics and tests. | Implemented by convention mapping providers. |
| `MappingPlan` | Record | Describes a source/destination mapping plan. | Returned by mapping plan providers. |
| `MappingPlanMember` | Record | Describes one convention member decision. | Returned inside mapping plans. |
| `MappingPlanFinding` | Record | Describes a mapping-plan warning or error. | Returned inside mapping plans and surfaced by diagnostics. |
| `MappingPlanFindingSeverity` | Enum | Describes mapping-plan finding severity. | Info, warning, or error. |
| `IProjection<TSource, TDestination>` | Interface | Provides an explicit LINQ expression projection. | Yes. |
| `INamedProjection<TSource, TDestination>` | Interface | Adds an explicit projection name. | Yes, when multiple projections share the same source/destination pair. |
| `IParameterizedProjection<TSource, TDestination, TParameters>` | Interface | Provides an explicit LINQ projection with a parameter object. | Yes, for tenant/user/current-time/culture scenarios. |
| `INamedParameterizedProjection<TSource, TDestination, TParameters>` | Interface | Adds an explicit name to a parameterized projection. | Yes, when multiple parameterized shapes share a tuple. |
| `IProjectionRegistry` | Interface | Resolves registered projections by pair and optional name. | No, inject it. |
| `IParameterizedProjectionRegistry` | Interface | Resolves registered parameterized projections by tuple and optional name. | No, inject it. |
| `IProjectionValidator` | Interface | Validates projection registrations and high-risk expression patterns. | No, inject or use in tests. |
| `IProjectionPlanProvider` | Interface | Exposes deterministic projection plans. | No, inject it for CI reports. |
| `ProjectionRegistration` | Record | Describes a registered projection. | Returned by the registry. |
| `ProjectionPlan` | Record | Describes one registered static or parameterized projection. | Returned by `IProjectionPlanProvider`. |
| `ProjectionValidationReport` | Record | Contains projection validation findings. | Returned by the validator. |
| `ProjectionValidationFinding` | Record | One projection validation finding with stable code. | Returned by validation reports. |
| `ProjectionValidationMode` | Enum | Selects disabled, warning, or error projection validation. | Configure through `MappingOptions`. |
| `QueryableProjectionExtensions` | Static class | Adds `ProjectWith` helpers to `IQueryable<T>`. | Use extension methods. |
| `ISecureIdCodec` | Interface | Application-owned secure ID codec. | Yes, if using secure ID mapping. |
| `SecureIdMapper` | Class | Mapper-friendly helper around `ISecureIdCodec`. | No, inject it into mapping rules. |

## Mapper Methods And Properties

| API | Signature | What Happens | Important Notes |
| --- | --- | --- | --- |
| `IMapper.Map<TDestination>` | `TDestination Map<TDestination>(object? source)` | Returns default for null source, returns source if assignable to destination, maps supported collections, or finds exactly one explicit rule. | Throws when no rule or multiple rules match. |
| `IMapper.Map` | `object? Map(object? source, Type destinationType)` | Runtime destination equivalent of generic mapping. | Throws `ArgumentNullException` when destination type is null. |
| `IObjectMappingRule.CanMap` | `bool CanMap(Type sourceType, Type destinationType)` | Tells AstraFlow whether this rule owns a mapping pair. | Exactly one active rule should return true for a pair. |
| `IObjectMappingRule.Map` | `object? Map(object? source, Type destinationType, IMapper mapper)` | Performs the mapping. | Implementations should cast to the expected source type and return the requested destination. |
| `IDeclaredObjectMappingRule.DeclaredMappings` | `IReadOnlyCollection<ObjectMappingPair> DeclaredMappings { get; }` | Lists the mapping pairs owned by the rule. | Required by default because `MappingOptions.RequireDeclaredMappingRules` is true. |
| `ObjectMappingPair.Create` | `static ObjectMappingPair Create<TSource, TDestination>()` | Creates a pair using generic source/destination types. | Prefer this over manual `typeof(...)` repetition. |
| `ObjectMappingPair.ToString` | `string ToString()` | Returns `SourceType.FullName -> DestinationType.FullName`. | Used in diagnostics. |
| `IObjectMappingValidator.Validate` | `void Validate(MappingOptions options)` | Validates declared rule ownership, duplicate pairs, missing rule acceptance, and declaration drift. | Throws `InvalidOperationException` for catalog problems. |
| `IMappingPlanProvider.GetMappingPlans` | `IReadOnlyCollection<MappingPlan> GetMappingPlans()` | Returns deterministic mapping plans. | Convention mapping uses this so every convention-created member can be reviewed. |
| `IProjection.Expression` | `Expression<Func<TSource, TDestination>> Expression { get; }` | Supplies the projection expression. | Keep it provider-translatable; do not call services or `IMapper` inside it. |
| `INamedProjection.Name` | `string Name { get; }` | Supplies the projection name. | Names are case-insensitive during lookup and must be unique per source/destination pair. |
| `IParameterizedProjection.Expression` | `Expression<Func<TSource, TParameters, TDestination>> Expression { get; }` | Supplies a projection expression with a parameter object. | Use for scalar external values instead of complex closure capture. |
| `INamedParameterizedProjection.Name` | `string Name { get; }` | Supplies the parameterized projection name. | Names are unique per source/destination/parameter tuple. |
| `IProjectionRegistry.Registrations` | `IReadOnlyList<ProjectionRegistration> Registrations { get; }` | Lists resolved projection registrations. | Useful for diagnostics, tests, and release checks. |
| `IProjectionRegistry.Get` | `IProjection<TSource, TDestination> Get<TSource, TDestination>()` | Resolves the only unnamed projection for a pair. | Throws if missing or ambiguous. |
| `IProjectionRegistry.Get` | `IProjection<TSource, TDestination> Get<TSource, TDestination>(string name)` | Resolves a named projection for a pair. | Throws if missing or duplicated. |
| `IProjectionRegistry.TryGet` | `bool TryGet<TSource, TDestination>(out IProjection<TSource, TDestination> projection)` | Attempts unnamed projection lookup. | Returns false for missing or ambiguous lookup. |
| `IProjectionRegistry.TryGet` | `bool TryGet<TSource, TDestination>(string name, out IProjection<TSource, TDestination> projection)` | Attempts named projection lookup. | Returns false for missing or ambiguous lookup. |
| `IParameterizedProjectionRegistry.GetParameterized` | `IParameterizedProjection<TSource, TDestination, TParameters> GetParameterized<TSource, TDestination, TParameters>()` | Resolves the only unnamed parameterized projection for a tuple. | Throws if missing or ambiguous. |
| `IParameterizedProjectionRegistry.GetParameterized` | `IParameterizedProjection<TSource, TDestination, TParameters> GetParameterized<TSource, TDestination, TParameters>(string name)` | Resolves a named parameterized projection for a tuple. | Throws if missing or duplicated. |
| `IProjectionValidator.Validate` | `ProjectionValidationReport Validate(MappingOptions options)` | Checks duplicates, invalid expressions, and high-risk expression patterns. | Does not print payload values. |
| `IProjectionPlanProvider.GetProjectionPlans` | `IReadOnlyCollection<ProjectionPlan> GetProjectionPlans()` | Returns deterministic projection plans. | Does not print payload or parameter values. |
| `ProjectWith` | `IQueryable<TDestination> ProjectWith<TSource, TDestination>(this IQueryable<TSource> query, IProjection<TSource, TDestination> projection)` | Applies a projection object's expression to a query. | Throws for null query or projection. |
| `ProjectWith` | `IQueryable<TDestination> ProjectWith<TSource, TDestination>(this IQueryable<TSource> query, Expression<Func<TSource, TDestination>> projection)` | Applies an inline expression to a query. | Useful when a separate projection class is unnecessary. |
| `ProjectWith` | `IQueryable<TDestination> ProjectWith<TSource, TDestination>(this IQueryable<TSource> query, IProjectionRegistry registry)` | Resolves and applies the only unnamed registered projection. | Throws for missing or ambiguous projections. |
| `ProjectWith` | `IQueryable<TDestination> ProjectWith<TSource, TDestination>(this IQueryable<TSource> query, IProjectionRegistry registry, string name)` | Resolves and applies a named registered projection. | Throws for missing or duplicate names. |
| `ProjectWith` | `IQueryable<TDestination> ProjectWith<TSource, TDestination, TParameters>(this IQueryable<TSource> query, IParameterizedProjection<TSource, TDestination, TParameters> projection, TParameters parameters)` | Binds a parameter object and applies a parameterized projection. | Does not execute the query. |
| `ProjectWith` | `IQueryable<TDestination> ProjectWith<TSource, TDestination, TParameters>(this IQueryable<TSource> query, IParameterizedProjectionRegistry registry, TParameters parameters)` | Resolves and applies the only unnamed parameterized projection. | Throws for missing or ambiguous projections. |
| `ProjectWith` | `IQueryable<TDestination> ProjectWith<TSource, TDestination, TParameters>(this IQueryable<TSource> query, IParameterizedProjectionRegistry registry, string name, TParameters parameters)` | Resolves and applies a named parameterized projection. | Throws for missing or duplicate names. |
| `ISecureIdCodec.Encrypt` | `string Encrypt(Guid id)` | Converts a raw `Guid` into an encrypted/public string. | AstraFlow does not provide cryptography. |
| `ISecureIdCodec.TryDecrypt` | `Guid? TryDecrypt(string? encryptedId)` | Converts an encrypted/public string back to a `Guid` when valid. | Return null for invalid input. |
| `SecureIdMapper.Encrypt` | `string Encrypt(Guid id)` | Encrypts a required ID through the codec. | Throws only if the codec throws. |
| `SecureIdMapper.Encrypt` | `string? Encrypt(Guid? id)` | Encrypts optional IDs and returns null for null input. | Useful for nullable foreign keys. |
| `SecureIdMapper.TryDecrypt` | `Guid? TryDecrypt(string? encryptedId)` | Attempts to decrypt through the codec. | Returns whatever the codec returns. |

## Mapping Options

| Option | Default | Meaning |
| --- | --- | --- |
| `MappingOptions.SectionName` | `"Mapping"` | Suggested configuration section name for application hosts. |
| `ValidateRuleCatalogOnStartup` | `true` | The hosted startup validator validates registered mapping rules when the app starts. |
| `RequireDeclaredMappingRules` | `true` | Every mapping rule must implement `IDeclaredObjectMappingRule`. |
| `ValidateProjectionCatalogOnStartup` | `true` | The hosted startup validator validates registered projections when the app starts. |
| `ProjectionValidationMode` | `Warning` | Projection findings are warnings by default. Use `Error` to fail strict startup validation. |

## Convention Mapping APIs

| API | Kind | What It Does | Notes |
| --- | --- | --- | --- |
| `AddAstraFlowConventionMapping` | Extension method | Registers opt-in convention mapping catalog, rule, plan provider, and startup validator. | Call after `AddAstraFlowMapper`. |
| `ConventionMappingCatalog` | Class | Holds profiles and exact pair registrations. | Use `AddProfile<TProfile>()` or `CreateMap<TSource, TDestination>()`. |
| `ConventionMappingProfile` | Abstract class | Groups convention mapping pairs. | Derive and call `CreateMap` in the constructor. |
| `AddValueTransformer` | Method | Adds an explicit convention value transformer for a value type. | Transformer usage is reported with `AFC014`. |
| `ConventionMappingExpression<TSource, TDestination>` | Class | Configures one pair. | Supports case-insensitive matching, include, ignore, sensitive-member allow rules, `ForMember`, `ForPath`, include-members, flattening, unflattening, inheritance, polymorphic derived mappings, before/after hooks, explicit reverse mapping, and update mapping opt-in. |
| `ForMember` | Method | Configures one destination member. | Supports explicit source members, custom source expressions, converters, resolvers, null substitution, conditions, and required destination rules. |
| `ForPath` | Method | Configures one nested destination path. | Supports custom destination paths for unflattening and path-specific member configuration. |
| `EnableFlattening` | Method | Enables nested source to flat destination matching for one pair. | Required before `Address.City` can map to `AddressCity`. |
| `EnableUnflattening` | Method | Enables flat source to nested destination path matching for one pair. | Required before `AddressCity` can map to `Address.City`. |
| `ReverseMap` | Method | Adds a reverse mapping pair explicitly. | Reverse mapping is never implicit. |
| `IncludeMembers` | Method | Includes child source members in destination matching. | Child members appear in mapping plans as included-member decisions. |
| `IncludeBase` | Method | Records an explicit base mapping relationship for a derived pair. | Inheritance usage is reported with `AFC017`. |
| `IncludeDerived` | Method | Registers a derived mapping pair for polymorphic convention dispatch. | Base plans report `AFC018`; derived plans report `AFC019`. |
| `BeforeMap` | Method | Registers a per-pair hook that runs before member assignment. | Hook usage is reported with `AFC015`; payload values are not reported. |
| `AfterMap` | Method | Registers a per-pair hook that runs after member assignment. | Hook usage is reported with `AFC016`; payload values are not reported. |
| `EnableUpdateMapping` | Method | Enables mapping into an existing destination instance for one pair. | Required before `IConventionMapper.MapInto` can update an existing object. |
| `ConventionMemberMappingExpression<TSource, TDestination, TDestinationMember>` | Class | Configures one destination member. | Use `MapFrom`, `ConvertUsing`, `ResolveUsing`, `NullSubstitute`, `Condition`, and `Required`. |
| `IConventionValueResolver<TSource, TDestinationMember>` | Interface | Resolves one destination member from a source object. | Resolver usage is reported in mapping plans and `AFC013` findings. |
| `IConventionMapper` | Interface | Provides convention-specific mapping operations. | Use `MapInto` for existing destination updates; read mapping can still use `IMapper`. |
| `ConventionMappingOptions` | Class | Controls convention matching, strict mode, and sensitive-field policy. | Strict mode and sensitive-field require-allow are enabled by default. |

## Convention Finding Codes

| Code | Meaning |
| --- | --- |
| `AFC001` | Destination member has no matched source member. |
| `AFC002` | Source member is not mapped to the destination. |
| `AFC003` | Case-insensitive matching found ambiguous source members. |
| `AFC004` | Sensitive member mapping requires an explicit allow rule. |
| `AFC005` | Source and destination member types are incompatible. |
| `AFC006` | Nullable source member may flow into a non-nullable destination member. |
| `AFC007` | Numeric member conversion requires an explicit converter. |
| `AFC008` | Source enum names do not exist on the destination enum. |
| `AFC009` | Required destination member has no source or is excluded from mapping. |
| `AFC010` | Constructor binding is ambiguous because multiple constructors are equally specific. |
| `AFC011` | Destination type has no usable constructor or no constructor whose parameters can all be mapped. |
| `AFC012` | Immutable destination member cannot be assigned and was not constructor-bound. |
| `AFC013` | Destination member is resolved by a configured value resolver. |
| `AFC014` | Destination member uses a configured value transformer. |
| `AFC015` | Convention mapping pair has before-map hooks. |
| `AFC016` | Convention mapping pair has after-map hooks. |
| `AFC017` | Convention mapping pair includes a base mapping pair. |
| `AFC018` | Convention mapping pair includes a derived mapping pair. |
| `AFC019` | Derived convention mapping can be selected by polymorphic dispatch. |
| `AFC020` | An unused source property was acknowledged for this pair (informational, 2.6.0). |

## Projection Finding Codes

| Code | Meaning |
| --- | --- |
| `AFP001` | Multiple unnamed projections share the same source/destination pair. |
| `AFP002` | Multiple named projections share the same source/destination pair and name, or a name is invalid. |
| `AFP004` | A projection returned a null expression. |
| `AFP101` | A projection calls `IMapper` inside the expression. |
| `AFP102` | A projection calls a custom method that a query provider may not translate. |
| `AFP103` | A projection uses non-deterministic values such as `DateTime.UtcNow` or `Guid.NewGuid()`. |
| `AFP104` | A projection captures a complex closure object. |
| `AFP105` | A projection contains an unsupported construction pattern. |
| `AFP106` | A projection exposes a raw public ID-shaped `Guid` member. |
| `AFP107` | A projection calls secure ID infrastructure inside a query expression. |

## Entity Framework Core Methods

| API | Signature | What Happens | Important Notes |
| --- | --- | --- | --- |
| `ValidateProjectionTranslation` | `string ValidateProjectionTranslation<TSource, TDestination>(this DbContext dbContext, IProjection<TSource, TDestination> projection) where TSource : class` | Builds a `DbSet<TSource>().Select(...)` query and asks EF Core for SQL. | Does not execute the query. Requires a relational provider. |
| `ValidateProjectionTranslation` | `string ValidateProjectionTranslation<TSource, TDestination, TParameters>(this DbContext dbContext, IParameterizedProjection<TSource, TDestination, TParameters> projection, TParameters parameters) where TSource : class` | Binds a parameter object and asks EF Core for SQL. | Does not execute the query. |
| `ValidateProjectionTranslations` | `EfCoreProjectionValidationReport ValidateProjectionTranslations(this DbContext dbContext, IProjectionRegistry registry)` | Validates every registered projection against the supplied DbContext. | Returns `AFPEF...` findings for EF Core model/provider failures. |
| `ValidateProjectionTranslations` | `EfCoreProjectionValidationReport ValidateProjectionTranslations(this DbContext dbContext, IProjectionRegistry registry, IReadOnlyDictionary<Type, object> parameterSamples)` | Validates registered projections with sample parameter objects. | Required for parameterized projection provider validation. |

## Entity Framework Core Finding Codes

| Code | Meaning |
| --- | --- |
| `AFPEF001` | EF Core could not translate or prepare the projection against the current `DbContext`. |
| `AFPEF002` | Projection source type is not mapped as an EF Core entity in the current `DbContext`. |
| `AFPEF003` | Parameterized projection validation is missing a sample parameter object. |

## Supported Collection Mapping Shapes

| Source | Destination | Result |
| --- | --- | --- |
| Any non-string `IEnumerable` | `List<TDestination>` | Returns `List<TDestination>`. |
| Any non-string `IEnumerable` | `TDestination[]` | Returns array. |
| Any non-string `IEnumerable` | `IEnumerable<TDestination>` | Returns `List<TDestination>` assignable to the interface. |
| Any non-string `IEnumerable` | `IReadOnlyList<TDestination>` | Returns `List<TDestination>` assignable to the interface. |

Each item is mapped through the same explicit rule lookup. Collection mapping does not create convention mappings for item types.

## Runtime Lifetimes

| Service | Lifetime | Why |
| --- | --- | --- |
| `IMediator`, `ISender`, `IPublisher` | Scoped | Handlers and behaviors often depend on scoped application services. |
| Request handlers | Scoped | Registered from scanned assemblies. |
| Notification handlers | Scoped | Registered from scanned assemblies. |
| `IMapper` | Scoped | Mapping rules may depend on scoped services such as `SecureIdMapper`. |
| `IObjectMappingValidator` | Scoped | Validates scoped rule instances safely. |
| `IProjectionRegistry` | Scoped | Resolves projection instances that may depend on scoped services. |
| `IProjectionValidator` | Scoped | Validates scoped projection instances safely. |
| `SecureIdMapper` | Scoped | Depends on application-provided `ISecureIdCodec`. |
| Mapping startup validator | Hosted service | Runs once at host startup when enabled. |

## Diagnostics Types

| Type | Kind | Purpose |
| --- | --- | --- |
| `IAstraFlowDiagnosticsReporter` | Interface | Creates in-memory, JSON, and Markdown diagnostics reports. |
| `AstraFlowDiagnosticsOptions` | Class | Configures diagnostics scanning and validation behavior. |
| `AstraFlowDiagnosticReport` | Record | Complete deterministic diagnostics report. |
| `AstraFlowManifest` | Record | Versioned partial snapshot of captured registrations, projections, and declared mapping plans. |
| `AstraFlowDiagnosticsSummary` | Record | Count summary suitable for health-check-style decisions. |
| `AstraFlowDiagnosticFinding` | Record | One severity-coded diagnostics finding. |
| `AstraFlowDiagnosticRegistration` | Record | One discovered AstraFlow service registration. |
| `DiagnosticSeverity` | Enum | Finding severity: `Info`, `Warning`, `Error`, or `Fatal`. |

## Diagnostics Methods And Properties

| API | Signature | What Happens | Important Notes |
| --- | --- | --- | --- |
| `CreateReport` | `AstraFlowDiagnosticReport CreateReport()` | Builds a deterministic report from the captured service descriptors and optional validation checks. | Does not include payload values or secrets. |
| `CreateJsonReport` | `string CreateJsonReport(JsonSerializerOptions? jsonOptions = null)` | Serializes the report as JSON. | Default output is indented camelCase JSON. |
| `CreateMarkdownReport` | `string CreateMarkdownReport()` | Renders summary, findings, and registration tables as Markdown. | Useful for local diagnostics, CI artifacts, and issue reports. |
| `CreateFlowManifest` | `AstraFlowManifest CreateFlowManifest()` | Creates a version 1 partial registration snapshot for review tooling. | Captures diagnostics service descriptors and mapping-plan providers; it is not an execution trace. |
| `CreateFlowManifestJson` | `string CreateFlowManifestJson(JsonSerializerOptions? jsonOptions = null)` | Serializes the same flow manifest as camelCase JSON. | Consumers create snapshots from app/test setup; the CLI compares saved manifests with matching scope. |
| `AstraFlowDiagnosticsOptions.AssemblyMarkerTypes` | `IList<Type>` | Adds assemblies to scan for request coverage. | Use this when request contracts live outside handler implementation assemblies. |
| `ValidateRequestCoverage` | `bool` default `true` | Reports missing request handlers and ambiguous request contracts. | Diagnostics only; it does not change mediator registration behavior. |
| `ValidateMappingCatalog` | `bool` default `true` | Resolves mapper validator and reports catalog validation failures. | May instantiate mapping rules through DI, same as mapper startup validation. |
| `IncludeInfoFindings` | `bool` default `true` | Adds count-oriented informational findings. | Disable when reports should include warnings/errors only. |

## Diagnostics Finding Codes

| Code | Severity | Meaning |
| --- | --- | --- |
| `AFD000` | `Info` | Registration counts were discovered. |
| `AFD101` | `Error` | Multiple request handlers are registered for the same closed request handler service. |
| `AFD102` | `Error` | A request type implements multiple `IRequest<TResponse>` contracts. |
| `AFD103` | `Error` | A scanned request type has no registered handler. |
| `AFD201` | `Warning` | A handler, behavior, or mapping rule is registered as singleton. |
| `AFD301` | `Error` | Mapper catalog validation failed. |
| `AFD302` | `Error` | Projection validation failed unexpectedly while diagnostics were generated. |
| `AFP...` | `Warning` or `Error` | Projection validation finding surfaced through diagnostics. |

## Testing Types

| Type | Kind | Purpose |
| --- | --- | --- |
| `FakeSender` | Class | Records requests and returns configured fake responses. |
| `FakePublisher` | Class | Records notifications and optionally runs configured fake handlers. |
| `FakeMediator` | Class | Combines fake sender and fake publisher behavior for `IMediator`, `ISender`, and `IPublisher` tests. |
| `RecordedRequest` | Record | Captures request object, request type, response type, and cancellation token. |
| `RecordedNotification` | Record | Captures notification object, notification type, and cancellation token. |
| `HandlerTestHarness<TRequest, TResponse>` | Class | Executes one request handler directly. |
| `PipelineTestHarness<TRequest, TResponse>` | Class | Executes pipeline behaviors around a terminal delegate. |
| `NotificationHandlerTestHarness<TNotification>` | Class | Executes one notification handler directly. |
| `AstraFlowAssertionException` | Exception | Assertion failure type used by framework-neutral helpers. |
| `ProjectionPlanAssertions` | Static class | Assertion helpers for deterministic projection plan tests. |
| `TestSecureIdCodec` | Class | Deterministic test-only secure ID codec. |

## Testing Assertion Helpers

| API | What It Checks |
| --- | --- |
| `SingleSent<TRequest>()` | Exactly one recorded request of the requested type exists. |
| `ShouldHaveSent<TRequest>()` | At least one recorded request of the requested type exists. |
| `ShouldNotHaveSent<TRequest>()` | No recorded request of the requested type exists. |
| `SinglePublished<TNotification>()` | Exactly one recorded notification of the requested type exists. |
| `ShouldHavePublished<TNotification>()` | At least one recorded notification of the requested type exists. |
| `ShouldNotHavePublished<TNotification>()` | No recorded notification of the requested type exists. |
| `ShouldMapTo<TDestination>()` | Mapper can map the supplied source to the requested destination. |
| `ShouldFailMappingTo<TDestination>()` | Mapper fails for the supplied source and destination. |
| `ShouldValidateMappings()` | Mapper catalog validation succeeds. |
| `ShouldDeclare<TSource, TDestination>()` | Mapping rule declares a source/destination pair. |
| `ShouldOwnMapping<TSource, TDestination>()` | Mapping rule owns a source/destination pair. |
| `ShouldResolveProjection<TSource, TDestination>()` | Projection registry can resolve an unnamed projection. |
| `ShouldResolveProjection<TSource, TDestination>(name)` | Projection registry can resolve a named projection. |
| `ShouldHaveNoProjectionFindings()` | Projection validator reports no findings. |
| `ShouldHaveProjectionFinding(code)` | Projection validation report contains a finding code. |
| `ShouldHaveProjectionPlan<TSource, TDestination>()` | Projection plan collection contains a static or parameterized plan for the requested pair. |
| `ShouldHaveParameterizedProjectionPlan<TSource, TDestination, TParameters>()` | Projection plan collection contains a parameterized plan with the requested parameter object type. |
| `ShouldHaveProjectionParameter(name)` | Projection plan contains the requested parameter member. |
| `ShouldHaveProjectionParameter(name, type)` | Projection plan contains the requested parameter member with the expected type display name. |
| `ShouldHaveSensitiveProjectionParameter(name)` | Projection plan contains the requested parameter member marked sensitive. |
| `ShouldHaveNonSensitiveProjectionParameter(name)` | Projection plan contains the requested parameter member marked non-sensitive. |
| `ShouldHaveProjectionMember(destinationMember, decision)` | Projection plan contains the requested destination member decision. |
| `ShouldHaveProjectionPlanFinding(code)` | Projection plan contains a finding code. |
| `ShouldHaveNoProjectionPlanFindings()` | Projection plan has no findings. |
| `ShouldHaveNoDiagnosticErrors()` | Diagnostics report has no error or fatal findings. |
| `ShouldHaveDiagnosticFinding(code)` | Diagnostics report contains a finding code. |
| `ShouldThrowAsync<TException>()` | Async operation throws the expected exception type. |
| `ShouldRoundTripSecureId()` | Secure ID codec encodes and decodes the supplied `Guid`. |

# Testing Handlers, Pipelines, and Mappings

`AstraFlow.Testing` equips unit and integration test suites with runner-neutral fakes, direct harnesses, deterministic codecs, and expressive domain assertions without requiring a full ASP.NET Core host.

**Upcoming in 2.7.0** — To exercise a typed stream without a service provider, supply behaviors in registration order and the handler delegate. The first behavior wraps the rest. On .NET 8 or later, a test referencing AstraFlow.Assertions can check the emitted sequence.

```csharp
var pipeline = new StreamPipelineTestHarness<ExportOrders, OrderRow>(
    behaviors, handler.Handle);
await pipeline.Execute(query, cancellationToken).Should().EqualAsync(expectedRows);
```

Each assertion enumerates the stream. Use a fresh execution when testing a single-use producer. For early exit, dispose the enumerator with `await using`.

To test your registered request pipeline in 2.7.0, pass the application's root service provider to `FeatureTestHarness`. Each send resolves `ISender` in a fresh scope and awaits disposal even when validation rejects the command. The caller owns the root provider. Singleton services and external data remain shared, so isolate those separately.

```csharp
using AstraFlow.Testing;

var feature = new FeatureTestHarness(provider);
var id = await feature.SendAsync(new CreateOrder("Notebook"), cancellationToken);
```

For a negative case, capture the validation exception with your test runner. With the optional AstraFlow.FluentValidation integration, use `exception.ToProblemDetailsErrors().ShouldContainOnlyValidationErrorsFor("Name")`. This compares the exact set of properties with nonempty message arrays using ordinal names. Pass no names to require zero errors. Failure messages include counts only. Test HTTP binding and request validation separately.

## Installation & Quick Test

Add `AstraFlow.Testing` to your xUnit, NUnit, MSTest, or TUnit test project:

```bash
dotnet add package AstraFlow.Testing
```

Use `FakeMediator` to record outbound requests and notifications with zero DI setup:

```csharp
using AstraFlow.Testing;

var mediator = new FakeMediator()
    .RespondWith<LookupCustomerQuery, CustomerDto>(new CustomerDto("c_123", "Ada Lovelace"))
    .CompleteWith<AuditCommand>((_, _) => Task.CompletedTask);

var dto = await mediator.Send(new LookupCustomerQuery("c_123"));

mediator.Requests.SingleSent<LookupCustomerQuery>();
mediator.Requests.ShouldNotHaveSent<DeleteCustomerCommand>();
```

## Fakes: `FakeMediator`, `FakeSender`, and `FakePublisher`

Configure deterministic behavior for commands, queries, async streams, and notifications:

- **`RespondWith<TRequest, TResponse>(value)` / `RespondWith(handler)`:** Stubs `IRequest<TResponse>` results.
- **`CompleteWith<TRequest>(handler)`:** Stubs void `IRequest` commands.
- **`StreamWith<TRequest, TResponse>(handler)`:** Stubs `IStreamRequest<TResponse>` async streams.
- **`OnPublish<TNotification>(handler)`:** Captures or reacts to `IPublisher.Publish` calls.

Verify recorded invocations via `MediatorAssertions`:

```csharp
mediator.Requests.ShouldHaveSent<LookupCustomerQuery>();
var recordedNotification = mediator.Notifications.SinglePublished<CustomerUpdatedNotification>();
```

## Direct Harnesses (`HandlerTestHarness` & `PipelineTestHarness`)

Exercise individual handlers or multi-stage behavior chains without configuring an entire application container:

```csharp
var handlerHarness = new HandlerTestHarness<CreateOrderCommand, Guid>(new CreateOrderHandler(store));
var orderId = await handlerHarness.Handle(new CreateOrderCommand("dev@example.com", 49.00m));

var pipelineHarness = new PipelineTestHarness<CreateOrderCommand, Guid>(
    [new TimingBehavior<CreateOrderCommand, Guid>(logger)],
    (req, ct) => handlerHarness.Handle(req, ct));

var result = await pipelineHarness.Execute(new CreateOrderCommand("dev@example.com", 49.00m));
```

## Mapping, Projection, Diagnostics, and Security Assertions

| Helper Class | Key Assertions & Utilities |
| --- | --- |
| `MappingRuleAssertions` | `rule.ShouldDeclare<TSource, TDestination>()`, `rule.ShouldOwnMapping<TSource, TDestination>()` |
| `MapperAssertions` | `mapper.ShouldMapTo<TDestination>(src)`, `mapper.ShouldFailMappingTo<TDestination>(src)`, `validator.ShouldValidateMappings()` |
| `ProjectionAssertions` | `registry.ShouldResolveProjection<TSrc, TDest>()`, `validator.ShouldHaveNoProjectionFindings()` |
| `DiagnosticsAssertions` | `report.ShouldHaveNoDiagnosticErrors()` |
| `ValidationAssertions` | `errors.ShouldContainValidationErrorFor("Email")`, `errors.ShouldNotContainValidationErrorFor("Notes")` |
| `SecureIdAssertions` & `TestSecureIdCodec` | `codec.ShouldRoundTripSecureId(id)` and deterministic `"test:<guid>"` codecs for unit tests |

## Related Guides

- Add general-purpose test checks with the `Should()` API in [AstraFlow Assertions](/docs/assertions).
- Validate EF Core SQL translation in [Entity Framework Core Projections](/docs/entity-framework-core).

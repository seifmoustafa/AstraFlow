# Getting Started with AstraFlow

Install AstraFlow, define a typed request and handler, configure dependency injection, and verify your application wiring in minutes. This guide walks through a complete end-to-end setup for a modern .NET application.

Prefer a ready-to-edit project? Follow the [feature starter](/docs/feature-kit) to generate an API with tests. To try a worker first, [publish an event in a console application](/docs/messaging#test-a-consumer-without-a-broker).

## Installation

Start with an empty ASP.NET Core application. The example uses the .NET 11 SDK. With the .NET 10 SDK, use `net10.0` instead. If you already have a host, run only the package command in its project directory.

```bash
dotnet new web -n OrderDemo -f net11.0
cd OrderDemo
dotnet add package AstraFlow --version 2.7.0
```

If your solution separates contracts and handlers into a class library that avoids DI container dependencies, install `AstraFlow.Contracts` in that core library and keep `AstraFlow` in the composition root.

## 1. Define Requests and Handlers

Save this example in `Orders.cs`. Model commands and queries as immutable records implementing `IRequest` (void) or `IRequest<TResponse>` (with a response value):

```csharp
using AstraFlow.Mediator;

public sealed record CreateOrderCommand(string CustomerEmail, decimal Total) : IRequest<Guid>;

public sealed class CreateOrderHandler : IRequestHandler<CreateOrderCommand, Guid>
{
    public Task<Guid> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        var orderId = Guid.NewGuid();
        return Task.FromResult(orderId);
    }
}
```

## 2. Add Explicit Object Mapping (Optional)

Save the optional example in `Mapping.cs`. When transforming domain entities into response DTOs, implement `IDeclaredObjectMappingRule` so every mapping pair is declared and validated when your host starts:

```csharp
using AstraFlow.Mapper;

public sealed record Order(Guid Id, string CustomerEmail, decimal Total);
public sealed record OrderSummaryDto(string CustomerEmail, decimal Total);

public sealed class OrderMappingRule : IDeclaredObjectMappingRule
{
    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings { get; } =
    [
        ObjectMappingPair.Create<Order, OrderSummaryDto>()
    ];

    public bool CanMap(Type sourceType, Type destinationType) =>
        sourceType == typeof(Order) && destinationType == typeof(OrderSummaryDto);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is Order order && destinationType == typeof(OrderSummaryDto))
        {
            return new OrderSummaryDto(order.CustomerEmail, order.Total);
        }

        throw new InvalidOperationException($"Unsupported mapping from {source?.GetType().Name} to {destinationType.Name}.");
    }
}
```

For zero-boilerplate compile-time mapping methods, see [Source-Generated Mapping](/docs/generated-mapping).

## 3. Register Services and Send Requests

Replace the contents of `Program.cs` with the following code. Call `AddAstraFlow` with assembly marker types from the assemblies containing your handlers and mapping rules:

```csharp
using AstraFlow;
using AstraFlow.Mediator;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAstraFlow(
    validateRequestCoverage: true,
    typeof(CreateOrderHandler));

var app = builder.Build();

app.MapPost("/orders", async (CreateOrderCommand command, ISender sender, CancellationToken ct) =>
{
    var orderId = await sender.Send(command, ct);
    return Results.Created($"/orders/{orderId}", new { id = orderId });
});

app.Run();
```

Run `dotnet run --no-launch-profile --urls http://127.0.0.1:5187`. In a second terminal, send a sample order.

```bash
curl -i http://127.0.0.1:5187/orders -H 'Content-Type: application/json' -d '{"customerEmail":"demo@example.com","total":42}'
```

Expect HTTP 201 and a JSON object with an `id`. The example generates a new ID for each request and stores no orders. To try a consumer without running a broker, follow the [messaging example](/docs/messaging). For a generated API with tests, try the [feature starter](/docs/feature-kit).

Setting `validateRequestCoverage: true` ensures startup fails immediately if any concrete `IRequest` or `IRequest<TResponse>` lacks an unambiguous handler.

## 4. Enable Compile-Time Guardrails

Pair your runtime setup with `AstraFlow.Analyzers` so missing handlers, duplicate registrations, or risky query projections surface right inside your IDE and CI builds:

```bash
dotnet add package AstraFlow.Analyzers
```

In your `.csproj`, keep the analyzer dependency build-time only:

```xml
<PackageReference Include="AstraFlow.Analyzers" Version="2.7.0" PrivateAssets="all" />
```

## Next Steps

- Exercise your order route with [an in-process HTTP test](/docs/http-testing#exercise-a-route-over-http).
- Add [authorization and request context](/docs/request-policies#authorization-and-context) before exposing protected operations.
- Move background work out of the request with [a transactional outbox](/docs/messaging#commit-business-changes-and-outgoing-messages-together).

- Learn how to add logging, caching, and validation stages in [Pipeline Behaviors](/docs/pipelines).
- Compare the package suite in the [Package Selection Guide](/docs/package-selection).
- Write fast unit tests without a container using [Testing Harnesses](/docs/testing).

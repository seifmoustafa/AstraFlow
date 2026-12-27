# Testing an API and its effects

**Upcoming in 2.7.0**

Upcoming in 2.7.0. Install only the test packages your application needs.

| Task | Package | Target |
| --- | --- | --- |
| Check status, headers or plain text | `AstraFlow.Assertions` | Existing supported targets |
| Assert JSON bodies or Problem Details | `AstraFlow.Assertions.Http` | .NET 8, 9 and 10 |
| Exercise middleware, binding, routing and endpoint results in process | `AstraFlow.Testing.AspNetCore` | .NET 10 |
| Verify mediator effects and run a rollback fixture | `AstraFlow.Testing` | Rollback requires .NET 8 or later |

The HTTP extensions work with any `HttpResponseMessage`, including one sent by an existing client. The host fixture uses ASP.NET Core TestHost. It has no dependency on the assertion packages, mediator or a test runner.

## Exercise a route over HTTP

Reference both optional packages in a .NET 10 test project. Use your existing registration and endpoint methods in place of the inline route when testing production code.

```csharp
using System.Net;
using System.Net.Http.Json;
using AstraFlow.Assertions;
using AstraFlow.Assertions.Http;
using AstraFlow.Testing.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

await using var host = await ApiTestHost.StartAsync(app =>
    app.MapPost("/products", (Product input) =>
        string.IsNullOrWhiteSpace(input.Code)
            ? Results.ValidationProblem(new Dictionary<string, string[]> { ["Code"] = ["Required"] })
            : Results.Created("/products/1", new { code = input.Code.Trim() })));

using var client = host.CreateClient();
using var invalid = await client.PostAsJsonAsync("/products", new Product(" "));
await invalid.Should().HaveValidationProblemAsync(HttpStatusCode.BadRequest, ["Code"]);

using var created = await client.PostAsJsonAsync("/products", new Product(" hat "));
await created.Should().HaveStatusCode(HttpStatusCode.Created)
    .HaveJsonAtAsync("/code", "\"hat\"");
await created.Should().HaveJsonEquivalentToAsync("""{"code":"hat"}""");

public sealed record Product(string? Code);
```

Supply `configureBuilder` to register authentication, authorization, controllers, data stores or test doubles before the host builds. The environment is `Testing`. Configure middleware in application order. Use `InScopeAsync` for setup or verification in a fresh scope, and materialize values before returning. The host disposes the scope, and the caller owns each client and response. TestHost bypasses sockets, TLS and reverse proxies. Use a separate deployment smoke test for those behaviors.

## Compare response documents

- `HaveJsonEquivalentToAsync` compares entire documents. Object names are case-sensitive, object member order is ignored, array order matters, and numbers must have the same spelling. Duplicate keys are rejected. Responses use the declared character set or UTF-8 by default. Invalid byte sequences fail the assertion without exposing the payload.
- `HaveJsonAtAsync` accepts a JSON Pointer. Use an empty string for the root, `/items/0` for an array element, `~1` for a slash and `~0` for a tilde. Expected values are JSON text, including the quotes around a JSON string.
- `HaveProblemDetailsAsync(HttpStatusCode.BadRequest, "urn:invalid")` checks the HTTP status, `application/problem+json` media type, matching integer body status and optional exact type. This deliberately requires a body status even if a server permits omitting it.
- `HaveValidationProblemAsync` also requires exactly the supplied field names under `errors`. Each must contain a nonempty array of strings. It does not compare localized messages.

These checks buffer the response and leave it open. Use bounded test responses and pass a cancellation token for the content read. Assertion failures omit body values. Transport exceptions and application logs follow their own policies.

## Verify application-specific results without a framework dependency

```csharp
var results = new ResultAdapter<Outcome<Product>, Product>(
    result => result.IsSuccess, result => result.Value);
var product = results.ShouldSucceed(createdResult);
var error = results.ShouldFail(rejectedResult).Error;
```

Replace `Outcome<T>` with the application's own type. Only success reads the value. The delegates run as supplied, and their exceptions propagate.

For unordered tags inside ordered records use `actual.Should().BeEquivalentTo(expected, o => o.IgnoringCollectionOrderAt("Rows.Tags"))`. Use `WithStrictOrderingAt` to keep one collection ordered after a global `IgnoringCollectionOrder()`. Global ordering calls reset earlier path settings. Paths omit indexes.

## Check events, pipelines and asynchronous effects

With the existing `FakePublisher` and `PipelineTestHarness` fixtures, assert actual entries and duplicates.

```csharp
publisher.Notifications.ShouldHavePublishedInOrder(typeof(Created), typeof(Indexed));
var run = await pipeline.ExecuteWithTraceAsync(command, token);
run.ShouldHaveEnteredInOrder(typeof(Authorize), typeof(Validate));
run.TerminalCalls.Should().Be(1);
```

The event check covers the whole recording by runtime type. Trace results record entered behaviors on a completed call, including repeated attempts. A short-circuit can produce zero terminal calls. Failures propagate. For concurrent behavior entries the recorded order is observation order.

On .NET 8 or later, poll an independent read until a condition becomes true.

```csharp
await Eventually.UntilAsync(
    ct => index.ContainsAsync(product.Id, ct),
    TimeSpan.FromSeconds(5),
    interval: TimeSpan.FromMilliseconds(100),
    cancellationToken: token);
```

Only false results are retried. The default interval is 50 ms. Probe exceptions propagate. Return a task promptly and honor its token. A deadline bounds the wait but cannot terminate uncooperative work. Keep probes read-only.

## Roll back a database test

On .NET 8 or later, provide an open `DbConnection` to an isolated test database. Use the same transaction for every command, including the code under test.

```csharp
await DatabaseTestScope.RunAsync(connection, async (transaction, ct) =>
{
    await repository.InsertAsync(product, transaction, ct);
    var found = await repository.FindAsync(product.Id, transaction, ct);
    found.Should().BeEquivalentTo(product);
}, token);
```

The fixture attempts rollback on success, exception and cancellation. If the callback and rollback both fail, an aggregate exception retains both. The caller owns the connection. Never commit the transaction or pass a production connection. Implicit commits, other connections, external messages and sequence increments can escape rollback.

import { LATEST_PUBLISHED_VERSION } from '@core/config/site-config';
import type { RawMilestone } from './model';

export const RAW_MILESTONES: RawMilestone[] = [
  {
    stepNumber: '01',
    id: 'contracts',
    packages: ['AstraFlow.Contracts'],
    codeLang: 'csharp',
    codeTitle: 'Application/Orders/CreateOrder.cs',
    code: `using AstraFlow.Mediator;

namespace Shop.Application.Orders;

public sealed record CreateOrder(string Sku, int Quantity) : IRequest<OrderCreated>;

public sealed record OrderCreated(Guid OrderId, string Sku);`,
    docHref: '/docs/architecture',
    secondaryLinkHrefs: ['/docs/package-selection', '/packages#AstraFlow.Contracts'],
  },
  {
    stepNumber: '02',
    id: 'mediator-pipelines',
    packages: ['AstraFlow.Mediator', 'AstraFlow.AspNetCore', 'AstraFlow.FluentValidation'],
    codeLang: 'csharp',
    codeTitle: 'Api/Program.cs',
    code: `using AstraFlow;
using AstraFlow.Mediator;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddAstraFlow(typeof(Program).Assembly);

var app = builder.Build();
app.MapPost("/orders", async (CreateOrder cmd, ISender sender, CancellationToken ct) =>
    Results.Created("/orders", await sender.Send(cmd, ct)));

app.Run();`,
    docHref: '/docs/mediator',
    secondaryLinkHrefs: ['/docs/getting-started', '/docs/generated-dispatch', '/docs/feature-kit', '/docs/request-policies'],
  },
  {
    stepNumber: '03',
    id: 'explicit-mapping',
    packages: [
      'AstraFlow.Mapper',
      'AstraFlow.Mapper.Conventions',
      'AstraFlow.Mapper.EntityFrameworkCore',
    ],
    codeLang: 'csharp',
    codeTitle: 'Infrastructure/Orders/OrderReadQueries.cs',
    code: `using AstraFlow.Mapper;
using AstraFlow.Mapper.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

public sealed record OrderSummaryDto(Guid Id, string Sku, int Quantity);

public static Task<List<OrderSummaryDto>> GetRecentOrdersAsync(
    OrdersDbContext db,
    IMapper mapper,
    CancellationToken ct) =>
    db.Orders
        .AsNoTracking()
        .ProjectTo<OrderSummaryDto>(mapper)
        .ToListAsync(ct);`,
    docHref: '/docs/mapper',
    secondaryLinkHrefs: ['/docs/generated-mapping', '/docs/compatibility', '/docs/mapping-upgrades'],
  },
  {
    stepNumber: '04',
    id: 'source-generators',
    packages: ['AstraFlow.Generators', 'AstraFlow.Analyzers'],
    codeLang: 'xml',
    codeTitle: 'Application/Shop.Application.csproj',
    code: `<ItemGroup>
  <PackageReference Include="AstraFlow.Mediator" Version="${LATEST_PUBLISHED_VERSION}" />
  <PackageReference Include="AstraFlow.Generators" Version="${LATEST_PUBLISHED_VERSION}" PrivateAssets="all" />
  <PackageReference Include="AstraFlow.Analyzers" Version="${LATEST_PUBLISHED_VERSION}" PrivateAssets="all" />
</ItemGroup>`,
    docHref: '/docs/generated-dispatch',
    secondaryLinkHrefs: ['/docs/getting-started', '/packages#AstraFlow.Generators'],
  },
  {
    stepNumber: '05',
    id: 'diagnostics-cli',
    packages: [
      'AstraFlow.Diagnostics',
      'AstraFlow.Security',
      'AstraFlow.OpenTelemetry',
      'AstraFlow.Cli',
    ],
    codeLang: 'bash',
    codeTitle: 'Install AstraFlow.Cli & inspect your solution',
    code: `# Install the AstraFlow global CLI tool (${LATEST_PUBLISHED_VERSION})
dotnet tool install --global AstraFlow.Cli --version ${LATEST_PUBLISHED_VERSION}

# Add core packages + telemetry to an API project
dotnet add package AstraFlow --version ${LATEST_PUBLISHED_VERSION}
dotnet add package AstraFlow.OpenTelemetry --version ${LATEST_PUBLISHED_VERSION}
dotnet add package AstraFlow.Security --version ${LATEST_PUBLISHED_VERSION}`,
    docHref: '/docs/diagnostics',
    secondaryLinkHrefs: ['/docs/secure-ids', '/docs/cli'],
  },
  {
    stepNumber: '06',
    id: 'testing-harnesses',
    packages: ['AstraFlow.Testing', 'AstraFlow.Assertions'],
    codeLang: 'csharp',
    codeTitle: 'Tests/Orders/CreateOrderTests.cs',
    code: `using AstraFlow.Assertions;

var result = await sender.Send(new CreateOrder("SKU-42", 2), ct);

result.OrderId.Should().NotBeEmpty();
result.Sku.Should().Be("SKU-42");

Func<Task> act = () => sender.Send(new CreateOrder("SKU-42", 2), ct);
await act.Should().NotThrowAsync();`,
    docHref: '/docs/testing',
    secondaryLinkHrefs: ['/docs/assertions', '/docs/package-selection', '/docs/http-testing', '/docs/messaging'],
  },
];


/** A second six-stop track follows one order from a starter to a receipt. */
export const DELIVERY_MILESTONES: RawMilestone[] = [
  {
    stepNumber: '01',
    id: 'starter',
    packages: ['AstraFlow.Cli'],
    codeLang: 'bash',
    codeTitle: 'Create a Minimal API',
    code: `dotnet tool install --global AstraFlow.Cli --version ${LATEST_PUBLISHED_VERSION}
astraflow feature add CreateOrder --preset minimal
astraflow feature add CreateOrder --preset minimal --write
dotnet test CreateOrder/Tests`,
    docHref: '/docs/feature-kit',
    secondaryLinkHrefs: ['/docs/cli', '/docs/request-policies'],
  },
  {
    stepNumber: '02',
    id: 'endpoint',
    packages: ['AstraFlow.Testing.AspNetCore', 'AstraFlow.Assertions.Http'],
    codeLang: 'csharp',
    codeTitle: 'Tests/OrderEndpoint.cs',
    code: `using System.Net;
using AstraFlow.Assertions;
using AstraFlow.Assertions.Http;
using AstraFlow.Testing.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

await using var host = await ApiTestHost.StartAsync(app =>
    app.MapPost("/orders", () => Results.Accepted("/orders/42")));
using var client = host.CreateClient();
using var result = await client.PostAsync("/orders", null);
result.Should().HaveStatusCode(HttpStatusCode.Accepted);`,
    docHref: '/docs/http-testing',
    secondaryLinkHrefs: ['/docs/aspnetcore', '/docs/assertions'],
  },
  {
    stepNumber: '03',
    id: 'publish',
    packages: ['AstraFlow.Messaging'],
    codeLang: 'csharp',
    codeTitle: 'ReceiptDemo/Program.cs',
    code: `using AstraFlow.Messaging;

var bus = new InMemoryMessageBus<OrderAccepted>([new Recorder()]);
var delivery = new MessageDelivery<OrderAccepted>(
    Guid.NewGuid(), new OrderAccepted(Guid.NewGuid()));
await bus.PublishAsync(delivery);
Console.WriteLine(bus.CompletedMessageIds.Count);

public sealed record OrderAccepted(Guid EventId);
public sealed class Recorder : IMessageConsumer<OrderAccepted>
{
    public Task ConsumeAsync(MessageDelivery<OrderAccepted> delivery,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}`,
    docHref: '/docs/messaging#test-a-consumer-without-a-broker',
    secondaryLinkHrefs: ['/docs/package-selection', '/docs/testing'],
  },
  {
    stepNumber: '04',
    id: 'transport',
    packages: ['AstraFlow.Bus', 'AstraFlow.Transport'],
    codeLang: 'bash',
    codeTitle: 'Worker project dependencies',
    code: `dotnet add package AstraFlow.Bus --version ${LATEST_PUBLISHED_VERSION}
dotnet add package AstraFlow.Transport --version ${LATEST_PUBLISHED_VERSION}
dotnet add package Microsoft.Extensions.DependencyInjection --version 10.0.2`,
    docHref: '/docs/messaging#connect-a-rabbitmq-worker',
    secondaryLinkHrefs: ['/docs/compatibility', '/docs/messaging'],
  },
  {
    stepNumber: '05',
    id: 'workflow',
    packages: ['AstraFlow.Workflows', 'AstraFlow.Scheduling', 'AstraFlow.Outbox'],
    codeLang: 'bash',
    codeTitle: 'Worker project dependencies',
    code: `dotnet add package AstraFlow.Workflows --version ${LATEST_PUBLISHED_VERSION}
dotnet add package AstraFlow.Scheduling --version ${LATEST_PUBLISHED_VERSION}
dotnet add package AstraFlow.Outbox --version ${LATEST_PUBLISHED_VERSION}`,
    docHref: '/docs/messaging#commit-business-changes-and-outgoing-messages-together',
    secondaryLinkHrefs: ['/docs/messaging#relay-committed-messages', '/docs/entity-framework-core'],
  },
  {
    stepNumber: '06',
    id: 'receipt',
    packages: ['AstraFlow.Messaging.Testing', 'AstraFlow.Messaging.Diagnostics'],
    codeLang: 'bash',
    codeTitle: 'AstraFlow repository root',
    code: `dotnet run --project examples/Messaging -c Release
dotnet test tests/AstraFlow.Messaging.Testing.Tests -c Release`,
    docHref: '/docs/messaging#deduplicate-business-effects',
    secondaryLinkHrefs: ['/docs/testing', '/docs/diagnostics'],
  },
];

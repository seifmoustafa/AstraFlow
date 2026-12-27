using AstraFlow;
using AstraFlow.AspNetCore;
using AstraFlow.Diagnostics;
using AstraFlow.FluentValidation;
using AstraFlow.Mediator;
using AstraFlow.OpenTelemetry;
using FluentValidation;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAstraFlow(
    validateRequestCoverage: true,
    assemblyMarkerTypes: typeof(Program));
builder.Services.AddAstraFlowDiagnostics(options => options.AssemblyMarkerTypes.Add(typeof(Program)));
builder.Services.AddAstraFlowAspNetCore();
builder.Services.AddAstraFlowStreamTelemetry();
builder.Services.AddAstraFlowStreamValidation();
builder.Services.AddScoped<IValidator<ExportOrders>, ExportOrdersValidator>();

var app = builder.Build();

app.MapPost("/orders", async (CreateOrderRequest request, ISender sender) =>
{
    var response = await sender.Send(new CreateOrderCommand(request.Number));
    return Results.Created($"/orders/{response.Id:N}", response);
});

app.MapGet("/orders/export", OrderExport.WriteAsync)
    .Produces(StatusCodes.Status200OK, contentType: "application/x-ndjson")
    .ProducesValidationProblem();

app.MapAstraFlowDiagnostics();
app.MapAstraFlowHealthSummary();

app.Run();

public sealed record CreateOrderRequest(string Number);

public sealed record CreateOrderCommand(string Number) : IRequest<CreateOrderResponse>;

public sealed record CreateOrderResponse(Guid Id, string Number);

public sealed class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, CreateOrderResponse>
{
    public Task<CreateOrderResponse> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        return Task.FromResult(new CreateOrderResponse(Guid.NewGuid(), request.Number));
    }
}

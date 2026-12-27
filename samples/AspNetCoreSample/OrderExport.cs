using System.Runtime.CompilerServices;
using System.Text.Json;
using AstraFlow.FluentValidation;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using FluentValidation;

internal static class OrderExport
{
    public static async Task WriteAsync(int count, IStreamSender sender, HttpContext context)
    {
        var token = context.RequestAborted;
        var stream = sender.CreateStream(new ExportOrders(count), token);
        try
        {
            // Advance inside the endpoint so validation can fail before the first write.
            context.Response.ContentType = "application/x-ndjson";
            await foreach (var row in stream.WithCancellation(token))
            {
                await context.Response.WriteAsync(JsonSerializer.Serialize(row, JsonSerializerOptions.Web) + "\n", token);
                await context.Response.Body.FlushAsync(token);
            }
        }
        catch (AstraFlowValidationException failure) when (!context.Response.HasStarted)
        {
            await Results.ValidationProblem(failure.ToProblemDetailsErrors()).ExecuteAsync(context);
        }
    }
}

public sealed record ExportOrders(int Count) : IStreamRequest<OrderRow>;
public sealed record OrderRow(string Number, string Status);
internal sealed record OrderRecord(string Number, string Status, string InternalNote);

public sealed class ExportOrdersValidator : AbstractValidator<ExportOrders>
{
    public ExportOrdersValidator()
    {
        RuleFor(request => request.Count).InclusiveBetween(1, 100)
            .WithMessage("Choose a count between 1 and 100.");
    }
}

public sealed class ExportOrdersHandler(IMapper mapper) : IStreamRequestHandler<ExportOrders, OrderRow>
{
    public async IAsyncEnumerable<OrderRow> Handle(
        ExportOrders request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var i = 1; i <= request.Count; i++)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            var order = new OrderRecord($"ORD-{i:D3}", "Ready", "Internal review complete");
            yield return mapper.Map<OrderRow>(order);
        }
    }
}

public sealed class OrderRowMapping : IDeclaredObjectMappingRule
{
    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings { get; } =
        [ObjectMappingPair.Create<OrderRecord, OrderRow>()];

    public bool CanMap(Type sourceType, Type destinationType) =>
        sourceType == typeof(OrderRecord) && destinationType == typeof(OrderRow);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        var order = (OrderRecord)source!;
        return new OrderRow(order.Number, order.Status);
    }
}

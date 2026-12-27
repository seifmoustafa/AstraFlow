using AstraFlow.Features;
using AstraFlow.Mediator;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddAstraFlowMediator();
builder.Services.AddAstraFlowFeature<Preview, Input, Output>();
var app = builder.Build();
app.MapPost("/preview", async (Input input, Feature<Preview, Input, Output> feature, CancellationToken token) =>
{
    var result = await feature.RunAsync(input, token);
    return result.Valid ? Results.Ok(result) : Results.BadRequest();
});
app.Run();

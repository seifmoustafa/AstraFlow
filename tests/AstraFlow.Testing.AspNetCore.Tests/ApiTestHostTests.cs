using System.Net;
using System.Net.Http.Json;
using AstraFlow.Assertions;
using AstraFlow.Assertions.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AstraFlow.Testing.AspNetCore.Tests;

public class ApiTestHostTests
{
    [Fact]
    public async Task RealEndpoints_BindJsonAndPreserveValidationFields()
    {
        await using var host = await ApiTestHost.StartAsync(app =>
            app.MapPost("/products", (Product input) => string.IsNullOrWhiteSpace(input.Code)
                ? Results.ValidationProblem(new Dictionary<string, string[]> { ["Code"] = ["Required"] })
                : Results.Created("/products/1", new { code = input.Code.Trim() })));
        using var client = host.CreateClient();
        using var invalid = await client.PostAsJsonAsync("/products", new Product(" "));
        await invalid.Should().HaveValidationProblemAsync(HttpStatusCode.BadRequest, ["Code"]);
        using var ok = await client.PostAsJsonAsync("/products", new Product(" hat "));
        await ok.Should().HaveStatusCode(HttpStatusCode.Created).HaveJsonAtAsync("/code", "\"hat\"");
    }

    [Fact]
    public async Task ScopedFixturesAndRequestsResolveIndependentInstancesAndDisposeThem()
    {
        var disposed = new List<Guid>();
        await using var host = await ApiTestHost.StartAsync(
            app => app.MapGet("/id", (Scoped item) => item.Id.ToString()),
            builder => builder.Services.AddScoped(_ => new Scoped(disposed)));
        using var client = host.CreateClient();
        var seeded = await host.InScopeAsync((services, _) =>
            Task.FromResult(services.GetRequiredService<Scoped>().Id));
        Assert.Contains(seeded, disposed);
        var first = await client.GetStringAsync("/id");
        var second = await client.GetStringAsync("/id");
        Assert.NotEqual(seeded.ToString(), first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task StartupFailure_DisposesResolvedServices()
    {
        var disposed = new List<Guid>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => ApiTestHost.StartAsync(app =>
        {
            app.Services.GetRequiredService<Scoped>();
            throw new InvalidOperationException();
        }, builder => builder.Services.AddSingleton(_ => new Scoped(disposed))));
        Assert.Single(disposed);
    }

    [Fact]
    public async Task CancellationPreventsConfigurationAndScopeExecution()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ApiTestHost.StartAsync(_ => Assert.Fail("Unexpected setup"), cancellationToken: cancellation.Token));
        await using var host = await ApiTestHost.StartAsync(_ => { });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            host.InScopeAsync<bool>((_, _) => throw new InvalidOperationException(), cancellation.Token));
    }

    public record Product(string? Code);

    private sealed class Scoped(List<Guid> disposed) : IAsyncDisposable
    {
        public Guid Id { get; } = Guid.NewGuid();

        public ValueTask DisposeAsync()
        {
            lock (disposed) disposed.Add(Id);
            return ValueTask.CompletedTask;
        }
    }
}

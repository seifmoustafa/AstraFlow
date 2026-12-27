using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AstraFlow.Testing.AspNetCore;

/// <summary>An isolated, in-process ASP.NET Core host for testing real routing, middleware and endpoints.</summary>
public sealed class ApiTestHost : IAsyncDisposable
{
    private readonly WebApplication app;

    private ApiTestHost(WebApplication app) => this.app = app;

    /// <summary>Builds and starts a test server. Register services before configuring the request pipeline.</summary>
    /// <remarks>The default environment is Testing. No network ports are opened by the test server.</remarks>
    public static async Task<ApiTestHost> StartAsync(
        Action<WebApplication> configureApp,
        Action<WebApplicationBuilder>? configureBuilder = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configureApp);
        cancellationToken.ThrowIfCancellationRequested();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        configureBuilder?.Invoke(builder);
        builder.WebHost.UseTestServer();
        var application = builder.Build();
        try
        {
            configureApp(application);
            await application.StartAsync(cancellationToken).ConfigureAwait(false);
            return new ApiTestHost(application);
        }
        catch
        {
            await application.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Creates a caller-owned client connected directly to this host.</summary>
    public HttpClient CreateClient() => app.GetTestClient();

    /// <summary>Runs a setup or verification operation in a fresh scope and asynchronously disposes the scope.</summary>
    /// <remarks>Materialize results before returning. Scoped services cannot outlive this operation.</remarks>
    public async Task<T> InScopeAsync<T>(
        Func<IServiceProvider, CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();
        await using var scope = app.Services.CreateAsyncScope();
        return await operation(scope.ServiceProvider, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Stops the host and releases its services.</summary>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await app.StopAsync().ConfigureAwait(false);
        }
        finally
        {
            await app.DisposeAsync().ConfigureAwait(false);
        }
    }
}

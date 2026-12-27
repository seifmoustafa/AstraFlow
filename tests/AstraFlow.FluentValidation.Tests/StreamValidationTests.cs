using System.Runtime.CompilerServices;
using AstraFlow.Mediator;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AstraFlow.FluentValidation.Tests;

public sealed class StreamValidationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Invalid_request_never_invokes_handler(bool runtime)
    {
        using var provider = CreateProvider();
        var sender = provider.GetRequiredService<IStreamSender>();
        var handler = provider.GetRequiredService<Probe>();
        var query = new Export(0);
        IAsyncEnumerable<object?> stream = runtime ? sender.CreateStream((object)query) : sender.CreateStream(query);
        Assert.Equal(0, handler.Validations);
        await using var iterator = stream.GetAsyncEnumerator();
        var failure = await Assert.ThrowsAsync<AstraFlowValidationException>(() => iterator.MoveNextAsync().AsTask());
        Assert.Single(failure.Errors);
        Assert.Equal(1, handler.Validations);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Each_enumeration_validates_once_and_disposes_on_early_exit()
    {
        using var provider = CreateProvider();
        var handler = provider.GetRequiredService<Probe>();
        var stream = provider.GetRequiredService<IStreamSender>().CreateStream(new Export(2));
        Assert.Equal(0, handler.Calls);
        for (var i = 0; i < 2; i++)
        {
            await using var iterator = stream.GetAsyncEnumerator();
            Assert.True(await iterator.MoveNextAsync());
            Assert.Equal("0", iterator.Current);
        }
        Assert.Equal(2, handler.Validations);
        Assert.Equal(2, handler.Calls);
        Assert.Equal(2, handler.Disposals);
    }

    [Fact]
    public async Task Cancelled_consumer_skips_validation_and_handler()
    {
        using var provider = CreateProvider();
        var stream = provider.GetRequiredService<IStreamSender>().CreateStream(new Export(1));
        await using var iterator = stream.GetAsyncEnumerator(new CancellationToken(true));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => iterator.MoveNextAsync().AsTask());
        var handler = provider.GetRequiredService<Probe>();
        Assert.Equal(0, handler.Validations);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Cancellation_during_validation_stops_before_handler()
    {
        using var provider = CreateProvider();
        using var source = new CancellationTokenSource();
        var probe = provider.GetRequiredService<Probe>();
        probe.RuleFor(x => x.Count).MustAsync((_, token) =>
        {
            Assert.Equal(source.Token, token);
            source.Cancel();
            return Task.FromResult(true);
        });
        var stream = provider.GetRequiredService<IStreamSender>().CreateStream(new Export(1), source.Token);
        await using var iterator = stream.GetAsyncEnumerator();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => iterator.MoveNextAsync().AsTask());
        Assert.Equal(1, probe.Validations);
        Assert.Equal(0, probe.Calls);
    }

    [Fact]
    public async Task Enumeration_token_cancels_and_disposes_active_handler()
    {
        using var provider = CreateProvider();
        using var source = new CancellationTokenSource();
        var stream = provider.GetRequiredService<IStreamSender>().CreateStream(new Export(2));
        await using var iterator = stream.GetAsyncEnumerator(source.Token);
        Assert.True(await iterator.MoveNextAsync());
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => iterator.MoveNextAsync().AsTask());
        Assert.Equal(1, provider.GetRequiredService<Probe>().Disposals);
    }

    [Fact]
    public async Task Valid_request_passes_all_items_through_unchanged()
    {
        using var provider = CreateProvider();
        var stream = provider.GetRequiredService<IStreamSender>().CreateStream(new Export(2));
        var items = new List<string>();
        await foreach (var item in stream)
            items.Add(item);

        Assert.Equal(new[] { "0", "1" }, items);
        Assert.Equal(1, provider.GetRequiredService<Probe>().Validations);
        Assert.Equal(1, provider.GetRequiredService<Probe>().Disposals);
    }

    [Fact]
    public async Task Existing_registration_does_not_enable_stream_validation()
    {
        using var provider = CreateProvider(false);
        var stream = provider.GetRequiredService<IStreamSender>().CreateStream(new Export(0));
        await using var iterator = stream.GetAsyncEnumerator();
        Assert.False(await iterator.MoveNextAsync());
        Assert.Equal(0, provider.GetRequiredService<Probe>().Validations);
    }

    private static ServiceProvider CreateProvider(bool enable = true)
    {
        var services = new ServiceCollection();
        services.AddAstraFlowMediator(typeof(Export));
        services.AddAstraFlowFluentValidation();
        if (enable)
            services.AddAstraFlowStreamValidation().AddAstraFlowStreamValidation();

        var handler = new Probe();
        services.AddSingleton(handler);
        services.AddSingleton<IValidator<Export>>(handler);
        return services.BuildServiceProvider();
    }

    public sealed record Export(int Count) : IStreamRequest<string>;

    public sealed class Probe : AbstractValidator<Export>
    {
        public int Validations;
        public int Calls;
        public int Disposals;

        public Probe()
        {
            RuleFor(x => x.Count).Must(count =>
            {
                Validations++;
                return count > 0;
            });
        }

        public IAsyncEnumerable<string> Execute(Export request)
        {
            Calls++;
            return Rows(request.Count);
        }

        private async IAsyncEnumerable<string> Rows(int count, [EnumeratorCancellation] CancellationToken token = default)
        {
            try
            {
                for (var i = 0; i < count; i++)
                {
                    await Task.Yield();
                    token.ThrowIfCancellationRequested();
                    yield return i.ToString();
                }
            }
            finally
            {
                Disposals++;
            }
        }
    }

    public sealed class ExportHandler(Probe state) : IStreamRequestHandler<Export, string>
    {
        public IAsyncEnumerable<string> Handle(Export request, CancellationToken cancellationToken)
            => state.Execute(request);
    }
}

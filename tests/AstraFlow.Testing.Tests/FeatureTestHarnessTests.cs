using AstraFlow.FluentValidation;
using AstraFlow.Mediator;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AstraFlow.Testing.Tests;

public sealed class FeatureTestHarnessTests
{
    [Fact]
    public async Task SendAsync_UsesRegisteredValidationAndDisposesEveryScope()
    {
        var visits = new List<Visit>();
        var services = new ServiceCollection();
        services.AddAstraFlowMediator();
        services.AddAstraFlowFluentValidation();
        services.AddScoped(_ =>
        {
            var visit = new Visit();
            visits.Add(visit);
            return visit;
        });
        services.AddScoped<IValidator<Create>, CreateValidator>();
        services.AddScoped<IRequestHandler<Create, string>, CreateHandler>();
        services.AddScoped<IRequestHandler<Cancel>, CancelHandler>();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        var harness = new FeatureTestHarness(provider);

        var failure = await Assert.ThrowsAsync<AstraFlowValidationException>(
            () => harness.SendAsync(new Create("")));
        failure.ToProblemDetailsErrors().ShouldContainOnlyValidationErrorsFor("Name");
        Assert.True(Assert.Single(visits).Disposed);
        Assert.False(visits[0].Handled);

        using var cancellation = new CancellationTokenSource();
        Assert.Equal("one", await harness.SendAsync(new Create("one"), cancellation.Token));
        Assert.Equal("two", await harness.SendAsync(new Create("two"), cancellation.Token));
        Assert.Equal(3, visits.Count);
        Assert.All(visits.Skip(1), visit =>
        {
            Assert.True(visit.Handled);
            Assert.True(visit.Disposed);
            Assert.Equal(cancellation.Token, visit.Token);
        });

        var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => harness.SendAsync(new Cancel(cancellation), cancellation.Token));
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Equal(4, visits.Count);
        Assert.True(visits[3].Disposed);
    }

    [Fact]
    public void ExactValidationErrors_UseOrdinalPropertySetsWithoutExposingData()
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Private"] = ["secret", "secret"],
            ["Unused"] = []
        };
        Assert.Same(errors, errors.ShouldContainOnlyValidationErrorsFor("Private", "Private"));
        var failure = Assert.Throws<AstraFlowAssertionException>(
            () => errors.ShouldContainOnlyValidationErrorsFor("private"));
        Assert.DoesNotContain("private", failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", failure.Message);
        Assert.Throws<AstraFlowAssertionException>(() => errors.ShouldContainOnlyValidationErrorsFor());
        errors.Clear();
        errors.ShouldContainOnlyValidationErrorsFor();
    }

    private sealed record Create(string Name) : IRequest<string>;
    private sealed record Cancel(CancellationTokenSource Source) : IRequest;

    private sealed class Visit : IAsyncDisposable
    {
        public bool Handled { get; set; }
        public bool Disposed { get; private set; }
        public CancellationToken Token { get; set; }

        public async ValueTask DisposeAsync()
        {
            await Task.Yield();
            Disposed = true;
        }
    }

    private sealed class CreateValidator : AbstractValidator<Create>
    {
        public CreateValidator(Visit visit)
        {
            RuleFor(request => request.Name).NotEmpty();
            RuleFor(request => request).CustomAsync((_, _, token) =>
            {
                visit.Token = token;
                return Task.CompletedTask;
            });
        }
    }

    private sealed class CreateHandler(Visit visit) : IRequestHandler<Create, string>
    {
        public Task<string> Handle(Create request, CancellationToken cancellationToken)
        {
            Assert.Equal(visit.Token, cancellationToken);
            visit.Handled = true;
            return Task.FromResult(request.Name);
        }
    }

    private sealed class CancelHandler(Visit visit) : IRequestHandler<Cancel>
    {
        public Task Handle(Cancel request, CancellationToken cancellationToken)
        {
            visit.Handled = true;
            request.Source.Cancel();
            return Task.FromCanceled(cancellationToken);
        }
    }
}

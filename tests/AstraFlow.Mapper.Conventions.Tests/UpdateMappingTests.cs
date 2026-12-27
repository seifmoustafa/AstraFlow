using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AstraFlow.Mapper.Conventions.Tests;

public sealed class UpdateMappingTests
{
    [Fact]
    public void PresentNullClearsAnExistingValueAndOmissionPreservesIt()
    {
        using var provider = Build(catalog => catalog.CreateMap<Patch, View>()
            .EnableUpdateMapping()
            .ForMember(view => view.Name, member => member.MapWhenPresent(input => input.Name)
                .Condition(input => input.Id != 0)));
        var mapper = provider.GetRequiredService<IConventionMapper>();
        var target = new View { Name = "old" };
        mapper.MapInto(new Patch(1, default), target);
        Assert.Equal("old", target.Name);
        mapper.MapInto(new Patch(0, new PatchValue<string?>("forbidden")), target);
        Assert.Equal("old", target.Name);
        mapper.MapInto(new Patch(1, new PatchValue<string?>(null)), target);
        Assert.Null(target.Name);
        mapper.MapInto(new Patch(1, new PatchValue<string?>("new")), target);
        Assert.Equal("new", target.Name);
        var plan = provider.GetRequiredService<IMappingPlanProvider>().GetMappingPlans().Single();
        Assert.Equal("MappedWhenPresent", plan.Members.Single(member => member.DestinationMember == "Name").Decision);
        Assert.True(PlanCoverage.ForMapping(plan, ["Name", "Id"]).IsComplete);
    }

    [Fact]
    public void SensitiveSourceCannotBypassExistingChecksThroughPatch()
    {
        using var provider = Build(catalog => catalog.CreateMap<Sensitive, View>()
            .EnableUpdateMapping()
            .ForMember(view => view.Name, member => member.MapWhenPresent(input => input.Password)));
        var mapper = provider.GetRequiredService<IConventionMapper>();
        var target = new View { Name = "original" };
        var failure = Assert.Throws<InvalidOperationException>(() =>
            mapper.MapInto(new Sensitive(1, new PatchValue<string?>("secret-value")), target));
        Assert.DoesNotContain("secret-value", failure.Message);
        Assert.Equal("original", target.Name);
    }

    [Fact]
    public void KeySync_PreservesIdentityAndKeepsMissingRowsUnlessExplicitlyRemoved()
    {
        using var provider = Build(catalog => catalog.CreateMap<Row, View>().EnableUpdateMapping());
        var mapper = provider.GetRequiredService<IConventionMapper>();
        var first = new View { Id = 1, Name = "old" };
        var second = new View { Id = 2, Name = "other" };
        var result = mapper.SynchronizeByKey(new[] { new Row(3, "third"), new Row(1, "changed") },
            new[] { first, second }, item => item.Id, item => item.Id);
        Assert.Equal(new[] { 3, 1, 2 }, result.Select(item => item.Id));
        Assert.Same(first, result[1]);
        Assert.Same(second, result[2]);
        Assert.Equal("changed", first.Name);
        var removed = mapper.SynchronizeByKey(new[] { new Row(1, "again") }, result,
            item => item.Id, item => item.Id, removeMissing: true);
        Assert.Same(first, Assert.Single(removed));
    }

    [Fact]
    public void DuplicateSourceKeysAreRejectedBeforeMutation()
    {
        using var provider = Build(catalog => catalog.CreateMap<Row, View>().EnableUpdateMapping());
        var mapper = provider.GetRequiredService<IConventionMapper>();
        var target = new View { Id = 1, Name = "original" };
        Assert.Throws<ArgumentException>(() => mapper.SynchronizeByKey(
            new[] { new Row(1, "updated"), new Row(1, "unexpected") }, new[] { target },
            item => item.Id, item => item.Id));
        Assert.Equal("original", target.Name);
        Assert.Throws<ArgumentException>(() => mapper.SynchronizeByKey(
            Array.Empty<Row>(), new[] { target, target }, item => item.Id, item => item.Id));
    }

    private static ServiceProvider Build(Action<ConventionMappingCatalog> configure)
    {
        var services = new ServiceCollection();
        services.AddAstraFlowMapper(Array.Empty<Type>());
        services.AddAstraFlowConventionMapping(configure);
        return services.BuildServiceProvider();
    }

    private sealed record Patch(int Id, PatchValue<string?> Name);
    private sealed record Sensitive(int Id, PatchValue<string?> Password);
    private sealed record Row(int Id, string Name);

    private sealed class View
    {
        public int Id { get; set; }
        public string? Name { get; set; }
    }
}

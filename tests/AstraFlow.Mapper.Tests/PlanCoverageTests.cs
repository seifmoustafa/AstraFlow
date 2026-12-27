using Xunit;

namespace AstraFlow.Mapper.Tests;

public sealed class PlanCoverageTests
{
    [Fact]
    public void MappingCoverage_CountsDistinctNamesAndRejectsOmissionsAndUnknownDecisions()
    {
        var plan = new MappingPlan("Source", "Destination",
        [
            new("Name", "Name", "MappedWhen", ""),
            new("Description", "Description", "Blocked", ""),
            new("Hidden", null, "Ignored", ""),
            new("Other", null, "Unknown", "")
        ], []);
        var coverage = PlanCoverage.ForMapping(plan, ["Name", "Other", "Name", "Hidden", "Description", "name"]);
        Assert.False(coverage.IsComplete);
        Assert.Equal(5, coverage.RequiredCount);
        Assert.Equal(new[] { "Description", "Hidden", "Other", "name" }, coverage.Missing);
    }

    [Fact]
    public void ProjectionCoverage_ChecksDeclaredNamesAndLeavesFreeTextBehind()
    {
        var plan = new ProjectionPlan("Source", "Destination", null, "Projection", null, [],
        [
            new("Name", "private", "Assigned", "private"),
            new("Title", "private", "Constructed", "private"),
            new("Label", null, "Parameterized", "private"),
            new("Extra", null, "Unknown", "private")
        ], []);
        Assert.True(PlanCoverage.ForProjection(plan, ["Name", "Title", "Label"]).IsComplete);
        Assert.Equal(new[] { "Extra", "Missing" }, PlanCoverage.ForProjection(plan, ["Missing", "Extra"]).Missing);
        Assert.Throws<ArgumentException>(() => PlanCoverage.ForProjection(plan, [""]));
    }
}

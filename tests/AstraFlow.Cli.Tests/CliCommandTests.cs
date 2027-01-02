using System.Diagnostics;
using System.Text.Json;
using AstraFlow.Cli;
using AstraFlow.Assertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace AstraFlow.Cli.Tests;

public sealed class CliCommandTests
{
    private static readonly DateTimeOffset FixedTimestamp = new(2026, 6, 2, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CreateInspectReport_ReturnsExpectedJsonShape()
    {
        var json = Program.CreateInspectReport("AstraFlow.slnx", FixedTimestamp);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        root.GetProperty("command").GetString().Should().Be("inspect");
        root.GetProperty("timestamp").GetString().Should().Be("2026-06-02T12:00:00.0000000Z");
        root.GetProperty("path").GetString().Should().EndWith("AstraFlow.slnx");
        root.GetProperty("status").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void InspectStreams_ReportsOnlyDeclarationsAndOptInCallsWithoutValues()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Export.cs"), """
            services.AddAstraFlowStreamValidation().AddAstraFlowStreamTelemetry(); // secret
            var message = "IStreamRequestHandler<Secret, string> AddAstraFlowStreamValidation()";
            // class Fake : IStreamRequest<Secret> { }
            record Export(string Token = "secret") : IStreamRequest<Row>;
            class ExportHandler : Base,
                global::AstraFlow.Mediator.IStreamRequestHandler<
                    Export, /* secret */ Row> { }
            class Trace<T, TRow> : IStreamPipelineBehavior<T, TRow> where T : IStreamRequest<TRow> { }
            class Legacy : MediatR.IStreamRequest<Row> { }
            class Wrong : IStreamRequestHandler<Row> { }
            """);

        var output = Run("inspect", "streams", temp.Path, "--detail", "-o", "json");
        using var document = JsonDocument.Parse(output);
        var section = Assert.Single(document.RootElement.GetProperty("sections").EnumerateArray());
        Assert.Equal("streams", section.GetProperty("name").GetString());
        var items = section.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(5, items.Length);
        var details = items.ToDictionary(item => item.GetProperty("type").GetString()!, item => item.GetProperty("detail").GetString());
        Assert.Equal("Export : IStreamRequest<Row>", details["stream-request"]);
        Assert.Equal("ExportHandler : IStreamRequestHandler<Export, Row>", details["stream-handler"]);
        Assert.Equal("Trace : IStreamPipelineBehavior<T, TRow>", details["stream-behavior"]);
        Assert.Equal("AddAstraFlowStreamTelemetry", details["stream-telemetry"]);
        Assert.Equal("AddAstraFlowStreamValidation", details["stream-validation"]);
        Assert.DoesNotContain("secret", output, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void InspectStreams_KeepsDistinctFilesAndDetectsChangedContractsInReportDiff()
    {
        using var temp = new TempDirectory();
        var first = Path.Combine(Directory.CreateDirectory(Path.Combine(temp.Path, "A")).FullName, "Query.cs");
        var second = Path.Combine(Directory.CreateDirectory(Path.Combine(temp.Path, "B")).FullName, "Query.cs");
        File.WriteAllText(first, "record Query : IStreamRequest<Row>;");
        File.Copy(first, second);
        var before = Run("inspect", "streams", temp.Path);
        Assert.Equal(before, Run("inspect", "streams", temp.Path));
        using var document = JsonDocument.Parse(before);
        var items = document.RootElement.GetProperty("sections")[0].GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.All(items.EnumerateArray(), item => Assert.Equal(JsonValueKind.Null, item.GetProperty("detail").ValueKind));
        Assert.NotEqual(items[0].GetProperty("id").GetString(), items[1].GetProperty("id").GetString());

        File.WriteAllText(first, "record Query : IStreamRequest<Other>;");
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, before);
        File.WriteAllText(afterPath, Run("inspect", "streams", temp.Path));
        using var diff = JsonDocument.Parse(Run("diff", beforePath, afterPath));
        Assert.Equal("changed", diff.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public void InspectStreams_EmptyForOrdinaryHandlersAndNonCode()
    {
        using var temp = new TempDirectory();
        var file = Path.Combine(temp.Path, "Query.cs");
        File.WriteAllText(file, "class Handler : IRequestHandler<Query, Row> { } // IStreamRequest<Row>");
        using var result = JsonDocument.Parse(Run("inspect", "streams", file));
        Assert.Equal("empty", result.RootElement.GetProperty("status").GetString());
        Assert.Contains("streams", Run("inspect", "--help"));
    }

    [Fact]
    public void InspectHandlers_ReturnsHandlerSection()
    {
        var output = Run("inspect", "handlers", FindRepoDirectory("src"), "--detail");

        using var document = JsonDocument.Parse(output);
        var section = document.RootElement.GetProperty("sections").EnumerateArray().Single();
        section.GetProperty("name").GetString().Should().Be("handlers");
        section.GetProperty("items").GetArrayLength().Should().BeGreaterThan(0);
    }

    [Fact]
    public void ValidateMissingPath_ReturnsErrorExitAndFinding()
    {
        var exitCode = Execute(
            ["validate", "missing-file.json"],
            out var output,
            out var error,
            FixedTimestamp);

        exitCode.Should().Be(1);
        error.Should().BeEmpty();

        using var document = JsonDocument.Parse(output);
        document.RootElement.GetProperty("status").GetString().Should().Be("error");
        document.RootElement.GetProperty("findings").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public void ReportMarkdown_ReturnsMarkdown()
    {
        var output = Run("report", FindRepoDirectory("src"), "-o", "markdown");

        output.Should().StartWith("# AstraFlow report report");
        output.Should().Contain("## handlers");
    }

    [Fact]
    public void ReportSarif_ReturnsSarifEnvelope()
    {
        var exitCode = Execute(
            ["validate", "missing-file.json", "-o", "sarif"],
            out var output,
            out var error,
            FixedTimestamp);

        exitCode.Should().Be(1);
        error.Should().BeEmpty();
        using var document = JsonDocument.Parse(output);
        document.RootElement.GetProperty("version").GetString().Should().Be("2.1.0");
        document.RootElement.GetProperty("runs").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public void Diff_ReturnsAddedAndRemovedItems()
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, ReportJson("handlers", "A"));
        File.WriteAllText(afterPath, ReportJson("handlers", "B"));

        var output = Run("diff", beforePath, afterPath);

        using var document = JsonDocument.Parse(output);
        document.RootElement.GetProperty("status").GetString().Should().Be("changed");
        document.RootElement.GetProperty("sections").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public void Diff_FlowManifests_ReportsChangesToExistingRegistrationAndPartialScope()
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, FlowManifestJson("Scoped"));
        File.WriteAllText(afterPath, FlowManifestJson("Singleton"));

        var output = Run("diff", beforePath, afterPath);

        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        root.GetProperty("status").GetString().Should().Be("changed");
        root.GetProperty("findings").EnumerateArray()
            .Should().Contain(finding => finding.GetProperty("code").GetString() == "AFCLI2408");
        var changed = root.GetProperty("sections").EnumerateArray()
            .Single(section => section.GetProperty("name").GetString() == "changed");
        changed.GetProperty("items").GetArrayLength().Should().Be(1);
        changed.GetProperty("items")[0].GetProperty("detail").GetString().Should().Contain("Scoped").And.Contain("Singleton");
    }

    [Fact]
    public void Diff_FlowManifests_RejectsDifferentSchemaVersions()
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, FlowManifestJson("Scoped", schemaVersion: 1));
        File.WriteAllText(afterPath, FlowManifestJson("Scoped", schemaVersion: 2));

        var exitCode = Execute(["diff", beforePath, afterPath], out _, out var error, FixedTimestamp);

        exitCode.Should().Be(1);
        error.Should().Contain("schema versions must match");
    }

    [Fact]
    public void Diff_FlowManifests_RejectsDifferentScopes()
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, FlowManifestJson("Scoped", scope: "registrations"));
        File.WriteAllText(afterPath, FlowManifestJson("Scoped", scope: "registrations-and-mappings"));

        var exitCode = Execute(["diff", beforePath, afterPath], out _, out var error, FixedTimestamp);

        exitCode.Should().Be(1);
        error.Should().Contain("scopes must match");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Diff_FlowManifests_RejectsMissingOrInvalidFormat(bool omitFormat)
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        var malformedManifest = FlowManifestJson("Scoped");
        malformedManifest = omitFormat
            ? malformedManifest.Replace("\"format\":\"astraflow.flow-manifest\",", string.Empty, StringComparison.Ordinal)
            : malformedManifest.Replace("astraflow.flow-manifest", "unknown.flow-manifest", StringComparison.Ordinal);
        File.WriteAllText(beforePath, malformedManifest);
        File.WriteAllText(afterPath, malformedManifest);

        var exitCode = Execute(["diff", beforePath, afterPath], out _, out var error, FixedTimestamp);

        exitCode.Should().Be(1);
        error.Should().Contain("Flow manifest fields require the 'astraflow.flow-manifest' format.");
    }

    [Fact]
    public void Diff_CliReports_RejectsMissingSectionsCollection()
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, "{\"command\":\"inspect\",\"status\":\"ok\"}");
        File.WriteAllText(afterPath, "{\"command\":\"inspect\",\"status\":\"ok\"}");

        var exitCode = Execute(["diff", beforePath, afterPath], out _, out var error, FixedTimestamp);

        exitCode.Should().Be(1);
        error.Should().Contain("CLI report sections must be an array.");
    }

    [Fact]
    public void Diff_FlowManifests_RejectsUnsupportedMatchingSchemaVersions()
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, FlowManifestJson("Scoped", schemaVersion: 2));
        File.WriteAllText(afterPath, FlowManifestJson("Scoped", schemaVersion: 2));

        var exitCode = Execute(["diff", beforePath, afterPath], out _, out var error, FixedTimestamp);

        exitCode.Should().Be(1);
        error.Should().Contain("schema version 2 is not supported");
    }

    [Fact]
    public void Diff_FlowManifests_RejectsMissingRecordCollections()
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, """
            {"format":"astraflow.flow-manifest","schemaVersion":1,"completeness":"partial","scope":"test","relationships":[],"mappingPlans":[]}
            """);
        File.WriteAllText(afterPath, FlowManifestJson("Scoped"));

        var exitCode = Execute(["diff", beforePath, afterPath], out _, out var error, FixedTimestamp);

        exitCode.Should().Be(1);
        error.Should().Contain("registrations must be an array");
    }

    [Fact]
    public void Diff_FlowManifests_RejectsMalformedRecordShapes()
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, """
            {"format":"astraflow.flow-manifest","schemaVersion":1,"completeness":"partial","scope":"test","registrations":[{}],"relationships":[],"mappingPlans":[]}
            """);
        File.WriteAllText(afterPath, FlowManifestJson("Scoped"));

        var exitCode = Execute(["diff", beforePath, afterPath], out _, out var error, FixedTimestamp);

        exitCode.Should().Be(1);
        error.Should().Contain("registrations[0].id must be a non-empty string");
    }

    [Fact]
    public void Diff_FlowManifests_RejectsMalformedMappingMemberCollections()
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, """
            {"format":"astraflow.flow-manifest","schemaVersion":1,"completeness":"partial","scope":"test","registrations":[],"relationships":[],"mappingPlans":[{"id":"mapping","sourceType":"Source","destinationType":"Destination","members":null,"provenance":{"kind":"mapping-plan-provider","confidence":"known"}}]}
            """);
        File.WriteAllText(afterPath, FlowManifestJson("Scoped"));

        var exitCode = Execute(["diff", beforePath, afterPath], out _, out var error, FixedTimestamp);

        exitCode.Should().Be(1);
        error.Should().Contain("mappingPlans[0].members must be an array");
    }

    [Fact]
    public void Diff_FlowManifests_RejectsDuplicateRecordIds()
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, DuplicateFlowManifestJson());
        File.WriteAllText(afterPath, FlowManifestJson("Scoped"));

        var exitCode = Execute(["diff", beforePath, afterPath], out _, out var error, FixedTimestamp);

        exitCode.Should().Be(1);
        error.Should().Contain("duplicate registration id");
    }

    [Fact]
    public void Diff_FlowManifests_ReportsAddedAndRemovedMappingPlansAndMembers()
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, MappingFlowManifestJson(includeMapping: false));
        File.WriteAllText(afterPath, MappingFlowManifestJson(includeMapping: true));

        var addedOutput = Run("diff", beforePath, afterPath);
        using var addedDocument = JsonDocument.Parse(addedOutput);
        var added = addedDocument.RootElement.GetProperty("sections")
            .EnumerateArray()
            .Single(section => section.GetProperty("name").GetString() == "added");
        added.GetProperty("items").GetArrayLength().Should().Be(2);

        File.WriteAllText(beforePath, MappingFlowManifestJson(includeMapping: true));
        File.WriteAllText(afterPath, MappingFlowManifestJson(includeMapping: false));

        var removedOutput = Run("diff", beforePath, afterPath);
        using var removedDocument = JsonDocument.Parse(removedOutput);
        var removed = removedDocument.RootElement.GetProperty("sections")
            .EnumerateArray()
            .Single(section => section.GetProperty("name").GetString() == "removed");
        removed.GetProperty("items").GetArrayLength().Should().Be(2);

        File.WriteAllText(beforePath, MappingFlowManifestJson(includeMapping: true, memberDecision: "mapped"));
        File.WriteAllText(afterPath, MappingFlowManifestJson(includeMapping: true, memberDecision: "ignored"));

        var changedOutput = Run("diff", beforePath, afterPath);
        using var changedDocument = JsonDocument.Parse(changedOutput);
        var changed = changedDocument.RootElement.GetProperty("sections")
            .EnumerateArray()
            .Single(section => section.GetProperty("name").GetString() == "changed");
        changed.GetProperty("items").GetArrayLength().Should().Be(1);
        changed.GetProperty("items")[0].GetProperty("id").GetString().Should().Contain("mapping-member:");
    }

    [Fact]
    public void Diff_FlowManifests_ReportsPipelineOrderAsChangedRegistrationData()
    {
        using var temp = new TempDirectory();
        var beforePath = Path.Combine(temp.Path, "before.json");
        var afterPath = Path.Combine(temp.Path, "after.json");
        File.WriteAllText(beforePath, FlowManifestJson("Scoped", registrationOrder: 0));
        File.WriteAllText(afterPath, FlowManifestJson("Scoped", registrationOrder: 1));

        var output = Run("diff", beforePath, afterPath);

        using var document = JsonDocument.Parse(output);
        var changed = document.RootElement.GetProperty("sections").EnumerateArray()
            .Single(section => section.GetProperty("name").GetString() == "changed");
        changed.GetProperty("items").GetArrayLength().Should().Be(1);
        changed.GetProperty("items")[0].GetProperty("detail").GetString().Should().Contain("registrationOrder");
    }

    [Fact]
    public void GraphDot_ReturnsDotGraph()
    {
        var output = Run("graph", FindRepoDirectory("src"), "--format", "dot", "--cluster");

        output.Should().StartWith("digraph AstraFlow");
        output.Should().Contain("root ->");
    }

    [Fact]
    public void GraphMermaid_ReturnsMermaidGraph()
    {
        var output = Run("graph", FindRepoDirectory("src"), "--format", "mermaid", "--direction", "LR");

        output.Should().StartWith("flowchart LR");
        output.Should().Contain("request_");
        output.Should().Contain("handler_");
    }

    [Fact]
    public void GraphMermaid_Builds_relational_chains_and_cycle_free_clusters()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "ConfirmReservationCommandHandler.cs"),
            "public sealed class ConfirmReservationCommandHandler : IRequestHandler<ConfirmReservationCommand, Result<ConfirmReservationResult>> { }");

        var output = Run("graph", temp.Path, "--format", "mermaid");

        output.Should().Contain("subgraph cluster_module_Core_feature_");
        output.Should().Contain("CMD: ConfirmReservationCommand");
        output.Should().Contain("ConfirmReservationResult");
        output.Should().Contain("ConfirmReservationCommandHandler");
        output.Should().NotContain("subgraph handlers");
    }

    [Fact]
    public void GraphMermaid_Can_group_relational_chains_by_module()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Handler.cs"),
            "public sealed class Handler : IRequestHandler<Request, Result<Response>> { }");

        var output = Run("graph", temp.Path, "--style", "relational", "--group-by", "module");

        output.Should().Contain("cluster_module_Core");
        output.Should().Contain("request_");
        output.Should().NotContain("Operations");
    }

    [Fact]
    public void GraphMermaid_Parses_handler_contracts_split_across_lines()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Handler.cs"),
            "public sealed class Handler : IRequestHandler<\n    ConfirmRequest,\n    Result<ConfirmResponse>> { }");

        var output = Run("graph", temp.Path, "--style", "relational");

        output.Should().Contain("ConfirmRequest");
        output.Should().Contain("ConfirmResponse");
    }

    [Fact]
    public void GraphCanvasJson_Contains_nodes_edges_ports_and_unescaped_generic_text()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "ConfirmReservationCommandHandler.cs"),
            "public sealed class ConfirmReservationCommandHandler : IRequestHandler<ConfirmReservationCommand, Result<ConfirmReservationResult>> { }");

        var output = Run("graph", temp.Path, "--format", "canvas-json");

        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        root.GetProperty("version").GetString().Should().Be("2.3.0");
        root.GetProperty("nodes").GetArrayLength().Should().Be(3);
        root.GetProperty("edges").GetArrayLength().Should().Be(2);
        root.GetProperty("nodes")[1].GetProperty("ports").GetProperty("in").GetArrayLength().Should().Be(1);
        output.Should().Contain("ConfirmReservationResult");
        output.Should().Contain("IRequestHandler<ConfirmReservationCommand");
    }

    [Fact]
    public void MarkdownReport_escapes_pipes_and_wraps_signatures_as_inline_code()
    {
        var report = new CliReport("report", FixedTimestamp.ToString("O"), "scope", "ok",
            [new CliSection("handlers", [new CliItem("Handler", "request-handler", "Handler.cs", "IRequestHandler<Request, Result<Response>> | detail")])], []);

        var output = Program.FormatReport(report, OutputFormat.Markdown);

        output.Should().Contain("`IRequestHandler<Request, Result<Response>> \\| detail`");
    }

    [Fact]
    public void GraphPipelineStyle_Emits_five_stages()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Handler.cs"), "public sealed class Handler : IRequestHandler<Request, Result<Response>> { }");

        var output = Run("graph", temp.Path, "--style", "pipeline", "--format", "mermaid");

        output.Should().Contain("1. Inbound Dispatch");
        output.Should().Contain("2. Pipeline Behaviors");
        output.Should().Contain("3. Core Execution");
        output.Should().Contain("4. Domain Events / Outbox");
        output.Should().Contain("5. Projections &amp; Mappers");
    }

    [Fact]
    public void GraphCanvasJson_Includes_notification_mapping_and_projection_nodes()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "RequestHandler.cs"),
            "public sealed class RequestHandler : IRequestHandler<Request, Result<Response>> { }");
        File.WriteAllText(Path.Combine(temp.Path, "EventHandler.cs"),
            "public sealed class EventHandler : INotificationHandler<ReservationConfirmed> { }");
        File.WriteAllText(Path.Combine(temp.Path, "MapRule.cs"),
            "public sealed class MapRule : IObjectMappingRule { }");
        File.WriteAllText(Path.Combine(temp.Path, "ReservationProjection.cs"),
            "public sealed class ReservationProjection : IProjection<Reservation, ReservationDto> { }");

        using var document = JsonDocument.Parse(Run("graph", temp.Path, "--format", "canvas-json"));
        var root = document.RootElement;
        var nodes = root.GetProperty("nodes").EnumerateArray().ToArray();

        nodes.Should().Contain(node => node.GetProperty("type").GetString() == "event");
        nodes.Should().Contain(node => node.GetProperty("type").GetString() == "notification-handler");
        nodes.Should().Contain(node => node.GetProperty("type").GetString() == "mapping");
        nodes.Should().Contain(node => node.GetProperty("type").GetString() == "projection");
        root.GetProperty("stats").GetProperty("events").GetInt32().Should().Be(1);
        root.GetProperty("stats").GetProperty("mappings").GetInt32().Should().Be(2);
        root.GetProperty("edges").GetArrayLength().Should().Be(5);
    }

    [Fact]
    public void GraphCanvasJson_Can_write_to_requested_file()
    {
        using var temp = new TempDirectory();
        var source = Path.Combine(temp.Path, "Handler.cs");
        var outputPath = Path.Combine(temp.Path, "graph.json");
        File.WriteAllText(source, "public sealed class Handler : IRequestHandler<Request, Result<Response>> { }");

        var exitCode = Execute(["graph", temp.Path, "-f", "canvas-json", "-o", outputPath], out _, out var error, FixedTimestamp);

        exitCode.Should().Be(0);
        error.Should().BeEmpty();
        JsonDocument.Parse(File.ReadAllText(outputPath)).RootElement.GetProperty("nodes").GetArrayLength().Should().Be(3);
    }

    [Fact]
    public void Scan_FindsMigrationCandidates()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Sample.cs"), "using MediatR; using AutoMapper;");

        var markdown = Run("scan", temp.Path, "-o", "markdown");
        markdown.Should().Contain("Request dispatch");
        markdown.Should().Contain("Object mapping");
        markdown.Should().NotContain("mediatr");
        markdown.Should().NotContain("automapper");

        var output = Run("scan", temp.Path);

        using var document = JsonDocument.Parse(output);
        document.RootElement.GetProperty("status").GetString().Should().Be("candidates");
        document.RootElement.GetProperty("sections")[0].GetProperty("items").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public void Scan_IgnoresPackageMentionsInCommentsStringsAndNegativeAssertions()
    {
        using var temp = new TempDirectory();
        var sourcePath = Path.Combine(temp.Path, "Sample.cs");
        const string source = """
            // AutoMapper and MediatR mentioned in comments are not package usage.
            string[] packageNames = ["MediatR", "AutoMapper"];
            packageNames.Should().NotContain(name => name.Contains("AutoMapper", StringComparison.OrdinalIgnoreCase));
            packageNames.Should().NotContain(name => name.Contains("MediatR", StringComparison.OrdinalIgnoreCase));
            """;
        File.WriteAllText(sourcePath, source);

        var output = Run("scan", temp.Path);

        using var document = JsonDocument.Parse(output);
        document.RootElement.GetProperty("status").GetString().Should().Be("ok");
        document.RootElement.GetProperty("sections").GetArrayLength().Should().Be(0);
        File.ReadAllText(sourcePath).Should().Be(source);
    }

    [Fact]
    public void Scan_FindsFullyQualifiedMigrationApiTypes()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Sample.cs"), """
            namespace Sample;
            public sealed class UsesLegacyApis
            {
                public global::MediatR.IRequestHandler<Request, Response> Handler { get; }
                public global::AutoMapper.IMapper Mapper { get; }
            }
            """);

        using var document = JsonDocument.Parse(Run("scan", temp.Path));
        var itemTypes = document.RootElement.GetProperty("sections")[0].GetProperty("items")
            .EnumerateArray()
            .Select(item => item.GetProperty("type").GetString())
            .ToArray();

        itemTypes.Should().BeEquivalentTo("automapper", "mediatr");
    }

    [Fact]
    public void Scan_FindsQualifiedMigrationCallsInsideConditionalBranches()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Sample.cs"), """
            #if ASTRAFLOW_NET8_OR_GREATER
            #if ASTRAFLOW_NESTED
            namespace Sample
            {
                public sealed class UsesLegacyApis
                {
                    public object Map(object source) => AutoMapper.Mapper.Map<object>(source);
                }
            }
            #endif
            #else
            using MediatR;
            #endif
            """);

        using var document = JsonDocument.Parse(Run("scan", temp.Path));
        var itemTypes = document.RootElement.GetProperty("sections")[0].GetProperty("items")
            .EnumerateArray()
            .Select(item => item.GetProperty("type").GetString())
            .ToArray();

        itemTypes.Should().BeEquivalentTo("automapper", "mediatr");
    }

    [Fact]
    public void Scan_FindsExactPackageReferencesInProjectsAndCentralProps()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Sample.csproj"), """
            <Project>
              <!-- AutoMapper in a comment is not a package reference. -->
              <PropertyGroup><Description>MediatR is mentioned as prose.</Description></PropertyGroup>
              <ItemGroup>
                <PackageReference Include="MediatR.Extensions.Microsoft.DependencyInjection" Version="12.0.0" />
                <PackageReference Include="MyMediatRHelper" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """);
        File.WriteAllText(Path.Combine(temp.Path, "Directory.Packages.props"), """
            <Project>
              <ItemGroup>
                <PackageVersion Include="AutoMapper" Version="15.0.0" />
              </ItemGroup>
            </Project>
            """);

        using var document = JsonDocument.Parse(Run("scan", temp.Path));
        var items = document.RootElement.GetProperty("sections")[0].GetProperty("items")
            .EnumerateArray()
            .ToArray();

        items.Should().HaveCount(2);
        items.Select(item => item.GetProperty("type").GetString())
            .Should()
            .BeEquivalentTo("automapper", "mediatr");
        items.Select(item => Path.GetFileName(item.GetProperty("source").GetString()))
            .Should()
            .BeEquivalentTo("Directory.Packages.props", "Sample.csproj");
    }

    [Fact]
    public void Scan_OrdersJsonAndMarkdownFindingsDeterministically()
    {
        using var temp = new TempDirectory();
        var firstDirectory = Directory.CreateDirectory(Path.Combine(temp.Path, "A")).FullName;
        var secondDirectory = Directory.CreateDirectory(Path.Combine(temp.Path, "B")).FullName;
        File.WriteAllText(Path.Combine(secondDirectory, "Sample.cs"), "using MediatR;");
        File.WriteAllText(Path.Combine(firstDirectory, "Sample.cs"), "using AutoMapper;");

        Run("scan", temp.Path).Should().Be(Run("scan", temp.Path));
        Run("scan", temp.Path, "-o", "markdown").Should().Be(Run("scan", temp.Path, "-o", "markdown"));
    }
    [Fact]
    public void AssertionsAnalyze_ReportsUnknownCandidatesWithoutSourceTextOrEdits()
    {
        using var temp = new TempDirectory();
        var sourcePath = Path.Combine(temp.Path, "Sample.cs");
        const string source = """
            // ignored.Should().Be("comment-secret");
            var note = "ignored.Should().Be(\"string-secret\")";
            value.Should().Be("value-secret").And.NotBeNull();
            handler.Should().Throw<ArgumentException>().WithMessage("message-secret");
            value.Should().UnsupportedAssertion();
            """;
        File.WriteAllText(sourcePath, source);

        var exitCode = Execute(["assertions", "analyze", temp.Path, "--format", "json"], out var output, out var error, FixedTimestamp);

        exitCode.Should().Be(2);
        error.Should().BeEmpty();
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        root.GetProperty("schemaVersion").GetInt32().Should().Be(1);
        root.GetProperty("status").GetString().Should().Be("partial");
        root.GetProperty("resolutionContext").GetString().Should().Be("host-framework-only");
        root.GetProperty("filesAnalyzed").GetInt32().Should().Be(1);
        var findings = root.GetProperty("findings").EnumerateArray().ToArray();
        findings.Count(item => item.GetProperty("code").GetString() == "AFCLI2404").Should().Be(5);
        findings.Where(item => item.GetProperty("code").GetString() == "AFCLI2404")
            .Should()
            .OnlyContain(item => item.GetProperty("classification").GetString() == "unknown");
        findings.Where(item => item.GetProperty("source").ValueKind != JsonValueKind.Null)
            .Should()
            .OnlyContain(item => item.GetProperty("source").GetString() == "Sample.cs");
        new[] { "comment-secret", "string-secret", "value-secret", "message-secret" }
            .Should()
            .OnlyContain(secret => !output.Contains(secret, StringComparison.Ordinal));
        File.ReadAllText(sourcePath).Should().Be(source);
    }

    [Fact]
    public void AssertionsAnalyze_ReportsSyntaxErrorsAsIncompleteReview()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Broken.cs"), "value.Should().Be(");

        var exitCode = Execute(["assertions", "analyze", temp.Path], out var output, out var error, FixedTimestamp);

        exitCode.Should().Be(2);
        error.Should().BeEmpty();
        using var document = JsonDocument.Parse(output);
        document.RootElement.GetProperty("status").GetString().Should().Be("partial");
        document.RootElement.GetProperty("findings").EnumerateArray()
            .Should()
            .Contain(finding => finding.GetProperty("code").GetString() == "AFCLI2401");
    }

    [Fact]
    public void AssertionsAnalyze_ReportsPartialContextWhenThereAreNoCandidates()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Plain.cs"), "internal sealed class Plain { }");

        var exitCode = Execute(["assertions", "analyze", temp.Path], out var output, out var error, FixedTimestamp);

        exitCode.Should().Be(2);
        error.Should().BeEmpty();
        using var document = JsonDocument.Parse(output);
        document.RootElement.GetProperty("status").GetString().Should().Be("partial");
        document.RootElement.GetProperty("findings").EnumerateArray()
            .Should()
            .ContainSingle(finding => finding.GetProperty("code").GetString() == "AFCLI2403");
    }

    [Fact]
    public void AssertionsAnalyze_RecognizesXmlAssertionNamesAsReviewCandidates()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "XmlSample.cs"), "document.Should().HaveRoot(\"root\").HaveElement(\"item\").HaveAttributeWithValue(\"id\", \"safe\");");

        var exitCode = Execute(["assertions", "analyze", temp.Path], out var output, out var error, FixedTimestamp);

        exitCode.Should().Be(2);
        error.Should().BeEmpty();
        using var report = JsonDocument.Parse(output);
        var findings = report.RootElement.GetProperty("findings").EnumerateArray().ToArray();
        findings.Count(finding => finding.GetProperty("code").GetString() == "AFCLI2404").Should().Be(3);
        findings.Where(finding => finding.GetProperty("code").GetString() == "AFCLI2404")
            .Should()
            .OnlyContain(finding => finding.GetProperty("classification").GetString() == "unknown");
    }

    [Fact]
    public void AssertionsAnalyze_UsesBoundSymbolsAndIgnoresUnrelatedShouldMethods()
    {
        using var temp = new TempDirectory();
        const string secret = "secret-value";
        File.WriteAllText(Path.Combine(temp.Path, "Bound.cs"), $$"""
            namespace Sample;
            public sealed class TextAssertions { public TextAssertions Be(string expected) => this; }
            public static class AssertionExtensions { public static TextAssertions Should(this string value) => new(); }
            public sealed class PlainResult { public bool Be(string expected) => true; }
            public sealed class PlainValue { public PlainResult Should() => new(); }
            public sealed class SampleCode
            {
                public void Run()
                {
                    "{{secret}}".Should().Be("{{secret}}");
                    new PlainValue().Should().Be("unrelated");
                }
            }
            """);

        var exitCode = Execute(["assertions", "analyze", temp.Path], out var output, out var error, FixedTimestamp);

        exitCode.Should().Be(2);
        error.Should().BeEmpty();
        using var document = JsonDocument.Parse(output);
        var findings = document.RootElement.GetProperty("findings").EnumerateArray().ToArray();
        findings.Should().Contain(finding => finding.GetProperty("code").GetString() == "AFCLI2405"
            && finding.GetProperty("classification").GetString() == "manual"
            && finding.GetProperty("method").GetString() == "Be"
            && finding.GetProperty("source").GetString() == "Bound.cs"
            && finding.GetProperty("line").GetInt32() == 10
            && finding.GetProperty("column").GetInt32() > 0);
        findings.Count(finding => finding.GetProperty("code").GetString() == "AFCLI2404").Should().Be(0);
        output.Should().NotContain("secret-value");
        output.Should().NotContain("unrelated");
    }

    [Fact]
    public void AssertionsAnalyze_UsesOnlyUnambiguousBuiltProjectMetadata()
    {
        using var temp = new TempDirectory();
        var project = Path.Combine(temp.Path, "Sample.csproj");
        File.WriteAllText(project, """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup><ProjectReference Include="../Domain/Domain.csproj" /></ItemGroup>
            </Project>
            """);
        File.WriteAllText(Path.Combine(temp.Path, "Sample.cs"), """
            using AstraFlow.Assertions;
            class Sample {
                void Test(Domain.Result result) {
                    result.IsFailure.Should().BeTrue();
                    result.Error.Code.Should().Be("private-value");
                }
            }
            """);
        var obj = Directory.CreateDirectory(Path.Combine(temp.Path, "obj")).FullName;
        var assets = Path.Combine(obj, "project.assets.json");
        void Restore(string asset) => File.WriteAllText(assets, JsonSerializer.Serialize(new
        {
            targets = new Dictionary<string, object>
            {
                ["net10.0"] = new Dictionary<string, object>
                {
                    ["Domain/1.0.0"] = new { type = "project", compile = new Dictionary<string, object> { [asset] = new { } } }
                }
            },
            libraries = new Dictionary<string, object> { ["Domain/1.0.0"] = new { type = "project", path = "../Domain/Domain.csproj" } },
            packageFolders = new { }
        }));
        int UnknownCalls()
        {
            Execute(["assertions", "analyze", project], out var json, out var error, FixedTimestamp).Should().Be(2);
            error.Should().BeEmpty();
            json.Should().NotContain("private-value");
            json.Should().NotContain(temp.Path);
            using var report = JsonDocument.Parse(json);
            return report.RootElement.GetProperty("findings").EnumerateArray()
                .Count(f => f.GetProperty("code").GetString() == "AFCLI2404");
        }

        Restore("bin/placeholder/Domain.dll");
        Assert.Equal(2, UnknownCalls());
        string Output(string configuration) =>
            Directory.CreateDirectory(Path.Combine(temp.Path, "bin", configuration, "net10.0")).FullName;
        var release = Path.Combine(Output("Release"), "Domain.dll");
        File.WriteAllText(release, "invalid metadata");
        Assert.Equal(2, UnknownCalls());
        var compilation = CSharpCompilation.Create("Domain", [CSharpSyntaxTree.ParseText("""
            namespace Domain;
            public record Result(bool IsFailure, Error Error);
            public record Error(string Code);
            """)], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using (var stream = File.Create(release))
            Assert.True(compilation.Emit(stream).Success);
        Assert.Equal(0, UnknownCalls());
        Restore("bin/placeholder/../Domain.dll");
        Assert.Equal(2, UnknownCalls());
        Restore("bin/placeholder/Domain.dll");
        File.Copy(release, Path.Combine(Output("Debug"), "Domain.dll"));
        Assert.Equal(2, UnknownCalls());
    }

    [Fact]
    public void AssertionsAnalyze_UsesExistingSingleTargetCompileMetadataWithoutRunningProjectTargets()
    {
        using var temp = new TempDirectory();
        var projectPath = Path.Combine(temp.Path, "MetadataSample.csproj");
        var sourcePath = Path.Combine(temp.Path, "Sample.cs");
        var markerPath = Path.Combine(temp.Path, "must-not-be-created.txt");
        var packageRoot = Path.Combine(temp.Path, "packages");
        var packagePath = Path.Combine(packageRoot, "assertion.metadata.fixture", "1.0.0");
        var assemblyPath = Path.Combine(packagePath, "lib", "net10.0", "AssertionMetadataFixture.dll");
        var assetsPath = Path.Combine(temp.Path, "obj", "project.assets.json");
        Directory.CreateDirectory(Path.GetDirectoryName(assemblyPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(assetsPath)!);
        File.Copy(typeof(MetadataFixtures.TextAssertions).Assembly.Location, assemblyPath);

        var escapedMarkerPath = System.Security.SecurityElement.Escape(markerPath);
        File.WriteAllText(projectPath, $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <Target Name="NeverExecute" BeforeTargets="Build">
                <WriteLinesToFile File="{escapedMarkerPath}" Lines="executed" />
              </Target>
            </Project>
            """);
        File.WriteAllText(sourcePath, "using AstraFlow.Cli.Tests.MetadataFixtures;\n\"source-secret\".Should().Be(\"expected-secret\");");

        var packageKey = "assertion.metadata.fixture/1.0.0";
        var assets = new
        {
            targets = new Dictionary<string, object>
            {
                ["net10.0"] = new Dictionary<string, object>
                {
                    [packageKey] = new
                    {
                        compile = new Dictionary<string, object>
                        {
                            ["lib/net10.0/AssertionMetadataFixture.dll"] = new { }
                        }
                    }
                }
            },
            libraries = new Dictionary<string, object>
            {
                [packageKey] = new { type = "package", path = packageKey }
            },
            packageFolders = new Dictionary<string, object>
            {
                [packageRoot + Path.DirectorySeparatorChar] = new { }
            }
        };
        File.WriteAllText(assetsPath, JsonSerializer.Serialize(assets));

        var exitCode = Execute(["assertions", "analyze", projectPath, "--format", "json"], out var output, out var error, FixedTimestamp);

        exitCode.Should().Be(2);
        error.Should().BeEmpty();
        using var report = JsonDocument.Parse(output);
        report.RootElement.GetProperty("resolutionContext").GetString().Should().Be("project-assets-metadata");
        report.RootElement.GetProperty("findings").EnumerateArray()
            .Should()
            .Contain(finding => finding.GetProperty("code").GetString() == "AFCLI2405"
                && finding.GetProperty("classification").GetString() == "manual"
                && finding.GetProperty("method").GetString() == "Be"
                && finding.GetProperty("source").GetString() == "Sample.cs");
        output.Should().NotContain("source-secret");
        output.Should().NotContain("expected-secret");
        File.Exists(markerPath).Should().BeFalse();
    }

    [Fact]
    public void AssertionsAnalyze_EmitsVerifiedMappingForOrdinalStringEqualityCalls()
    {
        using var temp = new TempDirectory();
        var projectPath = Path.Combine(temp.Path, "StringMetadataSample.csproj");
        var sourcePath = Path.Combine(temp.Path, "Sample.cs");
        var packageRoot = Path.Combine(temp.Path, "packages");
        var packagePath = Path.Combine(packageRoot, "assertion.string.fixture", "1.0.0");
        var assemblyPath = Path.Combine(packagePath, "lib", "net10.0", "AssertionSourceFixture.dll");
        var assetsPath = Path.Combine(temp.Path, "obj", "project.assets.json");
        Directory.CreateDirectory(Path.GetDirectoryName(assemblyPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(assetsPath)!);
        WriteStringAssertionMetadataFixture(assemblyPath);
        File.WriteAllText(projectPath, "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");
        File.WriteAllText(sourcePath, "using AwesomeAssertions;\n\"source-secret\".Should().Be(\"expected-secret\");\n\"source-secret\".Should().NotBe(\"unexpected-secret\");");

        var packageKey = "assertion.string.fixture/1.0.0";
        var assets = new
        {
            targets = new Dictionary<string, object>
            {
                ["net10.0"] = new Dictionary<string, object>
                {
                    [packageKey] = new
                    {
                        compile = new Dictionary<string, object>
                        {
                            ["lib/net10.0/AssertionSourceFixture.dll"] = new { }
                        }
                    }
                }
            },
            libraries = new Dictionary<string, object>
            {
                [packageKey] = new { type = "package", path = packageKey }
            },
            packageFolders = new Dictionary<string, object>
            {
                [packageRoot + Path.DirectorySeparatorChar] = new { }
            }
        };
        File.WriteAllText(assetsPath, JsonSerializer.Serialize(assets));

        var exitCode = Execute(["assertions", "analyze", projectPath, "--format", "json"], out var output, out var error, FixedTimestamp);

        exitCode.Should().Be(2);
        error.Should().BeEmpty();
        using var report = JsonDocument.Parse(output);
        var findings = report.RootElement.GetProperty("findings").EnumerateArray().ToArray();
        findings.Count(finding => finding.GetProperty("code").GetString() == "AFCLI2407").Should().Be(2);
        findings.Where(finding => finding.GetProperty("code").GetString() == "AFCLI2407")
            .Should()
            .OnlyContain(finding => finding.GetProperty("classification").GetString() == "verified"
                && finding.GetProperty("suggestion").GetString()!.Contains("ordinally", StringComparison.Ordinal));
        new[] { "source-secret", "expected-secret", "unexpected-secret" }
            .Should()
            .OnlyContain(secret => !output.Contains(secret, StringComparison.Ordinal));
    }

    [Fact]
    public void AssertionsAnalyze_DoesNotVerifyLookalikeStringAssertionMethods()
    {
        using var temp = new TempDirectory();
        var sourcePath = Path.Combine(temp.Path, "Lookalike.cs");
        File.WriteAllText(sourcePath, """
            namespace Custom.Assertions;
            public sealed class StringAssertions
            {
                public void Be(string expected, string because = "", params object[] becauseArgs) { }
                public void NotBe(string unexpected, string because = "", params object[] becauseArgs) { }
            }
            public static class AssertionExtensions
            {
                public static StringAssertions Should(this string actual) => new();
            }
            public static class Consumer
            {
                public static void Verify()
                {
                    "actual-secret".Should().Be("expected-secret");
                    "actual-secret".Should().NotBe("unexpected-secret");
                }
            }
            """);

        var exitCode = Execute(["assertions", "analyze", sourcePath, "--format", "json"], out var output, out var error, FixedTimestamp);

        exitCode.Should().Be(2);
        error.Should().BeEmpty();
        output.Should().NotContain("AFCLI2407");
        output.Should().Contain("\"classification\":\"manual\"");
        output.Should().NotContain("actual-secret");
        output.Should().NotContain("expected-secret");
        output.Should().NotContain("unexpected-secret");
    }

    [Fact]
    public void AssertionsAnalyze_RecognizesLocalAssertionVariablesAndReturnsTextReport()
    {
        using var temp = new TempDirectory();
        const string secret = "private-text";
        File.WriteAllText(Path.Combine(temp.Path, "Local.cs"), $$"""
            namespace Sample;
            public sealed class TextAssertions { public void Be(string expected) { } }
            public static class AssertionExtensions { public static TextAssertions Should(this string value) => new(); }
            public sealed class SampleCode
            {
                public void Run()
                {
                    var assertion = "{{secret}}".Should();
                    assertion.Be("{{secret}}");
                }
            }
            """);

        var exitCode = Execute(["assertions", "analyze", temp.Path, "--format", "text"], out var output, out var error, FixedTimestamp);

        exitCode.Should().Be(2);
        error.Should().BeEmpty();
        output.Should().Contain("Schema version: 1");
        output.Should().Contain("AFCLI2405 manual Be: Local.cs:9:");
        output.Should().NotContain("private-text");
        output.Should().NotContain(temp.Path);
    }

    [Fact]
    public void AssertionsAnalyze_RejectsUnsupportedFormatWithoutThrowing()
    {
        using var temp = new TempDirectory();

        var exitCode = Execute(["assertions", "analyze", temp.Path, "--format", "sarif"], out var output, out var error, FixedTimestamp);

        exitCode.Should().Be(1);
        output.Should().BeEmpty();
        error.Should().Contain("must be text or json");
    }

    [Fact]
    public void AssertionsAnalyze_ReportsConditionalCompilationAsIncomplete()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Conditional.cs"), """
            #if DEBUG
            internal sealed class DebugOnly { }
            #endif
            internal sealed class AlwaysIncluded { }
            """);

        var exitCode = Execute(["assertions", "analyze", temp.Path], out var output, out var error, FixedTimestamp);

        exitCode.Should().Be(2);
        error.Should().BeEmpty();
        using var document = JsonDocument.Parse(output);
        document.RootElement.GetProperty("findings").EnumerateArray()
            .Should()
            .Contain(finding => finding.GetProperty("code").GetString() == "AFCLI2402"
                && finding.GetProperty("source").GetString() == "Conditional.cs");
    }

    [Fact]
    public async Task InspectCommand_ExitsZeroAndPrintsJson()
    {
        var projectPath = FindRepoFile("src", "AstraFlow.Cli", "AstraFlow.Cli.csproj");
        var samplePath = FindRepoFile("AstraFlow.slnx");
        using var process = new Process();

        process.StartInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"run --project \"{projectPath}\" -- inspect \"{samplePath}\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        process.Start();
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        process.ExitCode.Should().Be(0, error);

        using var document = JsonDocument.Parse(output);
        document.RootElement.GetProperty("command").GetString().Should().Be("inspect");
        document.RootElement.GetProperty("path").GetString().Should().Be(Path.GetFullPath(samplePath));
    }

    [Fact]
    public void FeatureAdd_PreviewsThenWritesOnceAndProtectsEdits()
    {
        using var temp = new TempDirectory();
        Run("feature", "add", "CreateOrder", temp.Path).Should().Contain("Api/Feature.cs");
        Directory.GetFileSystemEntries(temp.Path).Should().BeEmpty();
        string[] args = ["feature", "add", "CreateOrder", temp.Path, "--write"];
        Run(args);
        var expectedVersion = System.Diagnostics.FileVersionInfo
            .GetVersionInfo(typeof(CliCommandTests).Assembly.Location).ProductVersion!.Split('+')[0];
        var references = Directory.GetFiles(temp.Path, "*.csproj", SearchOption.AllDirectories)
            .SelectMany(path => System.Xml.Linq.XDocument.Load(path).Descendants("PackageReference"))
            .Where(reference => reference.Attribute("Include")!.Value.StartsWith("AstraFlow.", StringComparison.Ordinal))
            .ToArray();
        Assert.NotEmpty(references);
        Assert.All(references, reference => Assert.Equal(expectedVersion, reference.Attribute("Version")!.Value));
        var file = Path.Combine(temp.Path, "CreateOrder", "Api", "Feature.cs");
        File.ReadAllText(file).Should().Contain("CreateOrderCommand");
        File.WriteAllText(file, "// edited");
        Execute(args, out _, out _, FixedTimestamp).Should().Be(1);
        File.ReadAllText(file).Should().Be("// edited");
    }

    [Theory]
    [InlineData("../Escape")]
    [InlineData("CON")]
    [InlineData("A/B")]
    [InlineData("class")]
    [InlineData("Test\n")]
    public void FeatureAdd_RejectsInvalidNames(string name)
    {
        using var temp = new TempDirectory();
        Execute(["feature", "add", name, temp.Path, "--write"], out _, out _, FixedTimestamp).Should().Be(1);
        Directory.GetFileSystemEntries(temp.Path).Should().BeEmpty();
    }

    [Fact]
    public void FeatureInspect_SeparatesRuleSourcesWithoutLiteralText()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Test.cs"), """
            record Input([property: MaxLength(50)] string Code);
            class Rules : AbstractValidator<Command>
            {
                public Rules() => RuleFor(x => x.Code).MaximumLength(200).WithMessage("secret");
            }
            """);
        var report = Run("feature", "inspect", temp.Path);
        report.Should().Contain("Input.Code MaxLength(50)");
        report.Should().Contain("Rules.Code MaximumLength(200)");
        report.Should().NotContain("secret");
    }

    [Theory]
    [InlineData("minimal")]
    [InlineData("mvc")]
    [InlineData("library")]
    [InlineData("worker")]
    [InlineData("slice")]
    [InlineData("crud")]
    public void StarterChecksNeverOverwriteChanges(string preset)
    {
        using var temp = new TempDirectory();
        string[] args = ["feature", "add", "Product", temp.Path, "--preset", preset];
        Run([.. args, "--write"]);
        Run([.. args, "--check"]).Should().Contain("match");
        var file = Directory.EnumerateFiles(temp.Path, "*.cs", SearchOption.AllDirectories).First();
        File.WriteAllText(file, "// custom");
        Execute([.. args, "--check"], out _, out _, FixedTimestamp).Should().Be(1);
        File.ReadAllText(file).Should().Be("// custom");
    }

    [Fact]
    public void DoctorExplainsGeneratedFeaturesAndDistinguishesRegistrationFromComments()
    {
        using var temp = new TempDirectory();
        Run("feature", "add", "Book", temp.Path, "--preset", "slice", "--write");
        Run("doctor", temp.Path).Should().Contain("Book | feature registration candidates: 0");
        File.WriteAllText(Path.Combine(temp.Path, "Program.cs"),
            "services.AddAstraFlowFeature<Features.Book.Book, Input, Output>();");
        Run("explain", "Book", temp.Path).Should().Contain("Book | feature registration candidates: 1");
        Run("feature", "add", "Product", temp.Path, "--preset", "crud", "--write");
        Run("doctor", temp.Path).Should().Contain("ReadItem | feature registration candidates: 0");
    }

    [Theory]
    [InlineData("Input")]
    [InlineData("Output")]
    [InlineData("Task")]
    [InlineData("CancellationToken")]
    [InlineData("IFeature")]
    public void SliceRejectsConflictingTypeNamesBeforeWriting(string name)
    {
        using var temp = new TempDirectory();
        foreach (var mode in new[] { "--write", "--restore-missing", "--check" })
            Execute(["feature", "add", name, temp.Path, "--preset", "slice", mode],
                out _, out _, FixedTimestamp).Should().Be(1);
        Directory.Exists(Path.Combine(temp.Path, name)).Should().Be(false);
    }

    [Theory]
    [InlineData("minimal")]
    [InlineData("mvc")]
    public void GeneratedHttpTestsUseTheSameStartupAsTheHost(string preset)
    {
        using var temp = new TempDirectory();
        Run("feature", "add", "Product", temp.Path, "--preset", preset, "--write");
        var app = File.ReadAllText(Path.Combine(temp.Path, "Product", "Api", "Program.cs"));
        var tests = File.ReadAllText(Path.Combine(temp.Path, "Product", "Tests", "HttpTests.cs"));
        foreach (var method in new[] { "FeatureStartup.Configure", "FeatureStartup.Map" })
        {
            app.Should().Contain(method);
            tests.Should().Contain(method);
        }
    }

    [Fact]
    public void DoctorFindsDerivedInterfacesAndExplainsWithoutLeakingValues()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Types.cs"), """
            interface IFetch<T> : IStreamRequest<T> { }
            interface IPage<T> : IFetch<T> { }
            record Orders(string Password = "hidden") : IPage<int>;
            record Missing() : IRequest;
            class Handle : IStreamRequestHandler<Orders,int> { }
            class Rules : AbstractValidator<Orders> { }
            """);
        Run("doctor", temp.Path).Should().Contain("Missing | handler candidates: 0");
        Run("inspect", "streams", temp.Path, "--detail", "-o", "json").Should().Contain("Orders : IPage<int>");
        var report = Run("explain", "Orders", temp.Path);
        report.Should().Contain("validator: Rules");
        report.Should().Contain("handler: Handle");
        report.Should().NotContain("hidden");
    }

    [Fact]
    public void DoctorFollowsHandlerAliasesAcrossFilesAndSubstitutesRequestPositions()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Contracts.cs"), """
            interface IQuery<R> : IRequest<R> { }
            interface IStreamQuery<R> : IStreamRequest<R> { }
            interface IQueryHandler<T,R> : IRequestHandler<T,R> where T : IQuery<R> { }
            interface IReverse<R,T> : IQueryHandler<T,R> where T : IQuery<R> { }
            interface IStreamQueryHandler<T,R> : global::AstraFlow.Mediator.IStreamRequestHandler<T,R> { }
            interface ICommandHandler<T> : IRequestHandler<T> { }
            """);
        File.WriteAllText(Path.Combine(temp.Path, "Queries.cs"), """
            record Fetch() : IQuery<int>;
            record Feed() : IStreamQuery<int>;
            record Save() : IRequest;
            record Direct() : IRequest<int>;
            class FetchHandler : IReverse<int, Fetch> { }
            class FeedHandler : IStreamQueryHandler<Feed,int> { }
            class SaveHandler : ICommandHandler<Save> { }
            class DirectHandler : IRequestHandler<Direct,int> { }
            """);
        var report = Run("doctor", temp.Path);
        foreach (var name in new[] { "Fetch", "Feed", "Save", "Direct" })
        {
            report.Should().Contain($"{name} | handler candidates: 1");
            Run("explain", name, temp.Path).Should().Contain($"handler: {name}Handler");
        }
        report.Should().Contain("4 request names, 0 requiring review.");
    }

    [Fact]
    public void DoctorCountsEachImplementationOnceAcrossDiamondAndClosedAliases()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Types.cs"), """
            record Fetch() : IRequest<int>;
            interface IClosed : IRequestHandler<Fetch,int> { }
            interface IAlias<T> : IRequestHandler<T,int> { }
            interface IAlias<T,R> : IRequestHandler<T,R> { }
            class First : IClosed, IAlias<Fetch>, IAlias<Fetch,int> { }
            class Second : IClosed { }
            """);
        var report = Run("explain", "Fetch", temp.Path);
        report.Should().Contain("Fetch | handler candidates: 2");
        report.Should().Contain("handler: First");
        report.Should().Contain("handler: Second");
        report.Should().Contain("Review ambiguous names or registrations.");
    }

    [Fact]
    public void DoctorKeepsDifferentRequestsAndUnrelatedInterfacesSeparate()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Types.cs"), """
            namespace A { interface IMarker<T> { } }
            namespace B { interface IMarker<T> { } }
            interface IReverse<R,T> : IRequestHandler<T,R> { }
            record Reply() : IRequest;
            record Fetch() : IRequest<Reply>;
            class Handler : IReverse<Reply,Fetch>, IMarker<Reply> { }
            """);
        Run("explain", "Fetch", temp.Path).Should().Contain("handler: Handler");
        var reply = Run("explain", "Reply", temp.Path);
        reply.Should().Contain("Reply | handler candidates: 0");
        reply.Should().Contain("Review missing handler");
    }

    [Fact]
    public void DoctorDoesNotGuessAmbiguousOrUnavailableHandlerAliases()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "Types.cs"), """
            namespace A { interface IAlias<T,R> : IRequestHandler<T,R> { } }
            namespace B { interface IAlias<R,T> : IRequestHandler<T,R> { } }
            record Fetch() : IRequest<int>;
            record Feed() : IStreamRequest<int>;
            record Missing() : IRequest;
            class Handle : IAlias<Fetch,int> { }
            class Stream : IExternalHandler<int,Feed> { }
            """);
        foreach (var name in new[] { "Fetch", "Feed" })
        {
            var report = Run("explain", name, temp.Path);
            report.Should().Contain("unresolved handler alias");
            report.Should().NotContain("Review missing handler");
        }
        Run("explain", "Missing", temp.Path).Should().Contain("Review missing handler");
    }

    [Fact]
    public void RestoreMissing_PreservesEditedFiles()
    {
        using var temp = new TempDirectory();
        string[] args = ["feature", "add", "Orders", temp.Path];
        Run([.. args, "--write"]);
        var folder = Path.Combine(temp.Path, "Orders", "Api");
        var file = Path.Combine(folder, "Program.cs");
        var original = File.ReadAllText(file);
        File.Delete(file);
        File.WriteAllText(Path.Combine(folder, "Feature.cs"), "// edit");
        Run([.. args, "--restore-missing"]).Should().Contain("Api/Program.cs");
        File.ReadAllText(file).Should().Be(original);
        File.ReadAllText(Path.Combine(folder, "Feature.cs")).Should().Be("// edit");
        Run([.. args, "--restore-missing"]).Should().Contain("No missing files.");
    }

    private static string Run(params string[] args)
    {
        var exitCode = Execute(args, out var output, out var error, FixedTimestamp);

        exitCode.Should().Be(0, error);
        error.Should().BeEmpty();
        return output;
    }

    private static int Execute(
        string[] args,
        out string output,
        out string error,
        DateTimeOffset timestamp)
    {
        using var outputWriter = new StringWriter();
        using var errorWriter = new StringWriter();
        var exitCode = Program.Execute(args, outputWriter, errorWriter, timestamp);
        output = outputWriter.ToString().Trim();
        error = errorWriter.ToString().Trim();
        return exitCode;
    }

    private static void WriteStringAssertionMetadataFixture(string assemblyPath)
    {
        const string source = """
            namespace AwesomeAssertions
            {
                public static class AssertionExtensions
                {
                    public static AwesomeAssertions.Primitives.StringAssertions Should(this string actual) => new();
                }
            }
            namespace AwesomeAssertions.Primitives
            {
                public sealed class StringAssertions : StringAssertions<StringAssertions> { }
                public class StringAssertions<TAssertions> where TAssertions : StringAssertions<TAssertions>
                {
                    public void Be(string expected, string because = "", params object[] becauseArgs) { }
                    public void NotBe(string unexpected, string because = "", params object[] becauseArgs) { }
                }
            }
            """;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "AwesomeAssertions",
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var output = File.Create(assemblyPath);
        var result = compilation.Emit(output);
        if (!result.Success)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, result.Diagnostics));
        }
    }

    private static string ReportJson(string section, string id)
    {
        return $$"""
            {"command":"inspect","timestamp":"2026-06-02T12:00:00.0000000Z","path":"sample","status":"ok","sections":[{"name":"{{section}}","items":[{"id":"{{id}}","type":"sample","source":"sample","detail":null}]}],"findings":[]}
            """;
    }

    private static string FlowManifestJson(
        string lifetime,
        int schemaVersion = 1,
        int? registrationOrder = null,
        string scope = "test")
    {
        return JsonSerializer.Serialize(new
        {
            format = "astraflow.flow-manifest",
            schemaVersion,
            completeness = "partial",
            scope,
            registrations = new[]
            {
                new
                {
                    id = "registration|handler",
                    category = "request-handler",
                    serviceType = "IRequestHandler",
                    implementationType = "Handler",
                    lifetime,
                    registrationOrder,
                    provenance = new { kind = "service-descriptor-snapshot", confidence = "known" }
                }
            },
            relationships = Array.Empty<object>(),
            mappingPlans = Array.Empty<object>()
        });
    }

    private static string MappingFlowManifestJson(bool includeMapping, string memberDecision = "mapped")
    {
        return JsonSerializer.Serialize(new
        {
            format = "astraflow.flow-manifest",
            schemaVersion = 1,
            completeness = "partial",
            scope = "test",
            registrations = Array.Empty<object>(),
            relationships = Array.Empty<object>(),
            mappingPlans = includeMapping
                ? new object[]
                {
                    new
                    {
                        id = "mapping|Source|Destination|0",
                        sourceType = "Source",
                        destinationType = "Destination",
                        provenance = new { kind = "mapping-plan-provider", confidence = "known" },
                        members = new[]
                        {
                            new
                            {
                                id = "mapping|Source|Destination|0|Name",
                                destinationMember = "Name",
                                sourceMember = "Name",
                                decision = memberDecision
                            }
                        }
                    }
                }
                : Array.Empty<object>()
        });
    }

    private static string DuplicateFlowManifestJson()
    {
        return JsonSerializer.Serialize(new
        {
            format = "astraflow.flow-manifest",
            schemaVersion = 1,
            completeness = "partial",
            scope = "test",
            registrations = new[]
            {
                new
                {
                    id = "duplicate",
                    category = "request-handler",
                    serviceType = "IRequestHandler",
                    implementationType = "Handler",
                    lifetime = "Scoped",
                    registrationOrder = (int?)null,
                    provenance = new { kind = "service-descriptor-snapshot", confidence = "known" }
                },
                new
                {
                    id = "duplicate",
                    category = "request-handler",
                    serviceType = "IRequestHandler",
                    implementationType = "OtherHandler",
                    lifetime = "Scoped",
                    registrationOrder = (int?)null,
                    provenance = new { kind = "service-descriptor-snapshot", confidence = "known" }
                }
            },
            relationships = Array.Empty<object>(),
            mappingPlans = Array.Empty<object>()
        });
    }

    private static string FindRepoFile(params string[] pathParts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(new[] { directory.FullName }.Concat(pathParts).ToArray());

            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Could not find repository file '{Path.Combine(pathParts)}'.");
    }

    private static string FindRepoDirectory(params string[] pathParts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(new[] { directory.FullName }.Concat(pathParts).ToArray());

            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException($"Could not find repository directory '{Path.Combine(pathParts)}'.");
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "AstraFlowCliTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}

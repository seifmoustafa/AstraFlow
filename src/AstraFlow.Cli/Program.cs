using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AstraFlow.Cli;

public static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static int Main(string[] args)
    {
        return Execute(args, Console.Out, Console.Error, DateTimeOffset.UtcNow);
    }

    public static int Execute(string[] args, TextWriter output, TextWriter error, DateTimeOffset timestamp)
    {
        if (args.Length == 0 || IsHelp(args[0]))
        {
            output.WriteLine(CliHelp.Text);
            return 0;
        }

        try
        {
            var command = args[0].ToLowerInvariant();
            if (command is "doctor" or "explain")
            {
                var diagnosis = SourceContracts.Report(command, args[1..]);
                (diagnosis.Error is null ? output : error).WriteLine(diagnosis.Error ?? diagnosis.Output);
                return diagnosis.ExitCode;
            }
            if (command == "feature")
            {
                var feature = FeatureCommand.Run(args[1..]);
                (feature.Error is null ? output : error).WriteLine(feature.Error ?? feature.Output);
                return feature.ExitCode;
            }

            var arguments = CliArguments.Parse(args.Skip(1), command);

            if (arguments.Help)
            {
                output.WriteLine(CliHelp.For(command));
                return 0;
            }

            var result = command switch
            {
                "inspect" => RunInspect(arguments, timestamp),
                "validate" => RunValidate(arguments, timestamp),
                "report" => RunReport(arguments, timestamp),
                "diff" => RunDiff(arguments, timestamp),
                "graph" => RunGraph(arguments, timestamp),
                "scan" => RunScan(arguments, timestamp),
                "assertions" => RunAssertions(arguments),
                _ => CliResult.Fail($"Unknown command '{args[0]}'.")
            };

            if (!string.IsNullOrWhiteSpace(result.Error))
            {
                error.WriteLine(result.Error);
                return result.ExitCode;
            }

            output.WriteLine(result.Output);
            return result.ExitCode;
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException
            or JsonException
            or KeyNotFoundException
            or InvalidOperationException
            or ArgumentException
            or NotSupportedException
            or System.Security.SecurityException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    public static string CreateInspectReport(string? path, DateTimeOffset timestamp)
    {
        var report = CreateInspectionReport("inspect", "all", path, includeDetail: false, timestamp);
        return FormatReport(report, OutputFormat.Json);
    }

    public static CliReport CreateInspectionReport(
        string command,
        string category,
        string? path,
        bool includeDetail,
        DateTimeOffset timestamp)
    {
        var target = ResolveReportPath(path);
        var sections = AstraFlowScanner.Inspect(target, category, includeDetail);
        var findings = sections.Count == 0
            ? [new CliFinding("AFCLI0001", "info", target, "No matching AstraFlow registrations or migration candidates were found.")]
            : Array.Empty<CliFinding>();

        return new CliReport(
            command,
            timestamp.UtcDateTime.ToString("O"),
            target,
            sections.Count == 0 ? "empty" : "ok",
            sections,
            findings);
    }

    public static string FormatReport(CliReport report, OutputFormat format)
    {
        return format switch
        {
            OutputFormat.Json => JsonSerializer.Serialize(report, JsonOptions),
            OutputFormat.Markdown => MarkdownFormatter.Format(report),
            OutputFormat.Sarif => SarifFormatter.Format(report),
            _ => TextFormatter.Format(report)
        };
    }

    public static string CreateGraph(string? path, GraphFormat format, string direction, bool cluster)
    {
        var target = ResolveReportPath(path);
        var report = CreateInspectionReport("graph", "all", target, includeDetail: true, DateTimeOffset.UtcNow);
        return format switch
        {
            GraphFormat.Dot => GraphFormatter.ToDot(report, cluster),
            GraphFormat.CanvasJson => GraphFormatter.ToCanvasJson(report, DateTimeOffset.UtcNow),
            _ => GraphFormatter.ToRelationalMermaid(report, direction, GraphGroupBy.Feature)
        };
    }

    private static CliResult RunInspect(CliArguments arguments, DateTimeOffset timestamp)
    {
        var category = "all";
        string? path = null;

        if (arguments.Positionals.Count > 0 && IsInspectCategory(arguments.Positionals[0]))
        {
            category = arguments.Positionals[0].ToLowerInvariant();
            path = arguments.Positionals.Count > 1 ? arguments.Positionals[1] : null;
        }
        else
        {
            path = arguments.Positionals.Count > 0 ? arguments.Positionals[0] : null;
        }

        if (arguments.Positionals.Count > (IsInspectCategory(arguments.Positionals.FirstOrDefault()) ? 2 : 1))
        {
            return CliResult.Fail("The inspect command accepts an optional category and one optional path.");
        }

        var report = CreateInspectionReport("inspect", category, path, arguments.Detail, timestamp);
        return CliResult.Success(FormatReport(report, arguments.Output));
    }

    private static CliResult RunValidate(CliArguments arguments, DateTimeOffset timestamp)
    {
        var path = arguments.Positionals.FirstOrDefault();
        var target = ResolveReportPath(path);
        var findings = new List<CliFinding>();

        if (!File.Exists(target) && !Directory.Exists(target))
        {
            findings.Add(new CliFinding("AFCLI1001", "error", target, "Target path does not exist."));
        }
        else if (Path.GetExtension(target).Equals(".json", StringComparison.OrdinalIgnoreCase))
        {
            using var stream = File.OpenRead(target);
            using var _ = JsonDocument.Parse(stream);
        }

        var report = new CliReport(
            "validate",
            timestamp.UtcDateTime.ToString("O"),
            target,
            findings.Any(f => f.Severity is "error" or "fatal") ? "error" : "ok",
            [],
            findings);

        return CliResult.Success(FormatReport(report, arguments.Output), report.Status == "ok" ? 0 : 1);
    }

    private static CliResult RunReport(CliArguments arguments, DateTimeOffset timestamp)
    {
        var path = arguments.Positionals.FirstOrDefault();
        var report = CreateInspectionReport("report", "all", path, includeDetail: true, timestamp);
        return CliResult.Success(FormatReport(report, arguments.Output));
    }

    private static CliResult RunDiff(CliArguments arguments, DateTimeOffset timestamp)
    {
        if (arguments.Positionals.Count != 2)
        {
            return CliResult.Fail("The diff command requires before and after JSON report paths.");
        }

        var beforePath = ResolveReportPath(arguments.Positionals[0]);
        var afterPath = ResolveReportPath(arguments.Positionals[1]);
        var beforeDocument = JsonDocument.Parse(File.ReadAllText(beforePath));
        var afterDocument = JsonDocument.Parse(File.ReadAllText(afterPath));
        using (beforeDocument)
        using (afterDocument)
        {
            var beforeIsManifest = FlowManifestSnapshot.IsManifest(beforeDocument.RootElement);
            var afterIsManifest = FlowManifestSnapshot.IsManifest(afterDocument.RootElement);
            var beforeHasManifestFields = FlowManifestSnapshot.HasManifestFields(beforeDocument.RootElement);
            var afterHasManifestFields = FlowManifestSnapshot.HasManifestFields(afterDocument.RootElement);
            if ((beforeHasManifestFields && !beforeIsManifest) || (afterHasManifestFields && !afterIsManifest))
            {
                return CliResult.Fail("Flow manifest fields require the 'astraflow.flow-manifest' format.");
            }

            if (beforeIsManifest != afterIsManifest)
            {
                return CliResult.Fail("The diff command cannot compare a flow manifest with a CLI report.");
            }

            if (beforeIsManifest)
            {
                var beforeSchemaVersion = FlowManifestSnapshot.GetSchemaVersion(beforeDocument.RootElement);
                var afterSchemaVersion = FlowManifestSnapshot.GetSchemaVersion(afterDocument.RootElement);
                if (beforeSchemaVersion != afterSchemaVersion)
                {
                    return CliResult.Fail($"Flow manifest schema versions must match (before: {beforeSchemaVersion}, after: {afterSchemaVersion}).");
                }

                if (beforeSchemaVersion != FlowManifestSnapshot.CurrentSchemaVersion)
                {
                    return CliResult.Fail($"Flow manifest schema version {beforeSchemaVersion} is not supported; supported version: {FlowManifestSnapshot.CurrentSchemaVersion}.");
                }

                var beforeManifest = FlowManifestSnapshot.Load(beforeDocument.RootElement);
                var afterManifest = FlowManifestSnapshot.Load(afterDocument.RootElement);
                if (!StringComparer.Ordinal.Equals(beforeManifest.Scope, afterManifest.Scope))
                {
                    return CliResult.Fail("Flow manifest scopes must match.");
                }

                var addedManifest = afterManifest.Items.Keys.Except(beforeManifest.Items.Keys, StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal).ToArray();
                var removedManifest = beforeManifest.Items.Keys.Except(afterManifest.Items.Keys, StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal).ToArray();
                var changedManifest = beforeManifest.Items.Keys.Intersect(afterManifest.Items.Keys, StringComparer.Ordinal)
                    .Where(id => !StringComparer.Ordinal.Equals(beforeManifest.Items[id], afterManifest.Items[id]))
                    .Order(StringComparer.Ordinal).ToArray();
                var manifestSections = new[]
                {
                    new CliSection("added", addedManifest.Select(id => new CliItem(id, "added", afterPath, afterManifest.Items[id])).ToArray()),
                    new CliSection("removed", removedManifest.Select(id => new CliItem(id, "removed", beforePath, beforeManifest.Items[id])).ToArray()),
                    new CliSection("changed", changedManifest.Select(id => new CliItem(id, "changed", $"{beforePath} -> {afterPath}", $"before: {beforeManifest.Items[id]}\nafter: {afterManifest.Items[id]}")).ToArray())
                };
                var manifestReport = new CliReport(
                    "diff",
                    timestamp.UtcDateTime.ToString("O"),
                    $"{beforePath} -> {afterPath}",
                    addedManifest.Length == 0 && removedManifest.Length == 0 && changedManifest.Length == 0 ? "ok" : "changed",
                    manifestSections,
                    [new CliFinding("AFCLI2408", "warning", "flow manifest", "Flow manifest diffs compare partial registration snapshots; absence does not prove that runtime behavior is unavailable.")]);

                return CliResult.Success(FormatReport(manifestReport, arguments.Output));
            }
        }

        var before = ReportSnapshot.Load(beforePath);
        var after = ReportSnapshot.Load(afterPath);
        var beforeItems = before.Items;
        var afterItems = after.Items;
        var added = afterItems.Except(beforeItems, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var removed = beforeItems.Except(afterItems, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var sections = new[]
        {
            new CliSection("added", added.Select(item => new CliItem(item, "added", afterPath, null)).ToArray()),
            new CliSection("removed", removed.Select(item => new CliItem(item, "removed", beforePath, null)).ToArray())
        };
        var report = new CliReport(
            "diff",
            timestamp.UtcDateTime.ToString("O"),
            $"{beforePath} -> {afterPath}",
            added.Length == 0 && removed.Length == 0 ? "ok" : "changed",
            sections,
            []);

        return CliResult.Success(FormatReport(report, arguments.Output));
    }

    private static CliResult RunGraph(CliArguments arguments, DateTimeOffset timestamp)
    {
        var path = arguments.Positionals.FirstOrDefault();
        var target = ResolveReportPath(path);
        var report = CreateInspectionReport("graph", "all", target, includeDetail: true, timestamp);
        var graph = arguments.GraphFormat switch
        {
            GraphFormat.Dot => GraphFormatter.ToDot(report, arguments.Cluster),
            GraphFormat.CanvasJson => GraphFormatter.ToCanvasJson(report, timestamp),
            _ => arguments.GraphStyle switch
            {
                GraphStyle.Pipeline => GraphFormatter.ToPipelineMermaid(report),
                GraphStyle.Events => GraphFormatter.ToEventsMermaid(report),
                _ => GraphFormatter.ToRelationalMermaid(report, arguments.Direction, arguments.GroupBy)
            }
        };

        if (arguments.OutputPath is not null)
        {
            var outputPath = Path.GetFullPath(arguments.OutputPath);
            File.WriteAllText(outputPath, graph);
            return CliResult.Success($"Wrote graph output to {outputPath}");
        }

        return CliResult.Success(graph);
    }

    private static CliResult RunScan(CliArguments arguments, DateTimeOffset timestamp)
    {
        var path = arguments.Positionals.FirstOrDefault();
        var target = ResolveReportPath(path);
        var sections = AstraFlowScanner.ScanMigrationCandidates(target);
        var report = new CliReport(
            "scan",
            timestamp.UtcDateTime.ToString("O"),
            target,
            sections.Count == 0 ? "ok" : "candidates",
            sections,
            []);

        return CliResult.Success(FormatReport(report, arguments.Output));
    }

    private static CliResult RunAssertions(CliArguments arguments)
    {
        if (arguments.Positionals.Count == 0 || !arguments.Positionals[0].Equals("analyze", StringComparison.OrdinalIgnoreCase))
        {
            return CliResult.Fail("The assertions command requires the 'analyze' subcommand.");
        }

        if (arguments.Positionals.Count > 2)
        {
            return CliResult.Fail("The assertions analyze command accepts one optional C# file, project, solution, or directory path.");
        }

        var target = ResolveReportPath(arguments.Positionals.Count == 2 ? arguments.Positionals[1] : null);
        var analysis = AssertionMigrationAnalyzer.Analyze(target);
        return CliResult.Success(FormatAssertionMigrationReport(analysis, arguments.Output), analysis.Status == "ok" ? 0 : 2);
    }

    private static string FormatAssertionMigrationReport(AssertionMigrationReport report, OutputFormat format)
    {
        if (format == OutputFormat.Json)
        {
            return JsonSerializer.Serialize(report, JsonOptions);
        }

        if (format != OutputFormat.Text)
        {
            throw new InvalidOperationException("Assertion analysis supports only text or json output.");
        }

        var builder = new StringBuilder();
        builder.AppendLine("AstraFlow assertion migration analysis");
        builder.AppendLine($"Schema version: {report.SchemaVersion}");
        builder.AppendLine($"Status: {report.Status}");
        builder.AppendLine($"Resolution context: {report.ResolutionContext}");
        builder.AppendLine($"Files analyzed: {report.FilesAnalyzed}");

        foreach (var finding in report.Findings)
        {
            var location = finding.Source is null
                ? string.Empty
                : $" {finding.Source}{(finding.Line is null ? string.Empty : $":{finding.Line}:{finding.Column}")}";
            var method = finding.Method is null ? string.Empty : $" {finding.Method}";
            builder.AppendLine($"{finding.Code} {finding.Classification}{method}:{location} {finding.Suggestion}");
        }

        return builder.ToString().TrimEnd();
    }

    private static bool IsInspectCategory(string? value)
    {
        return value is "handlers" or "streams" or "notifications" or "mappings" or "projections";
    }

    private static bool IsHelp(string argument)
    {
        return argument is "-h" or "--help" or "help";
    }

    private static string ResolveReportPath(string? path)
    {
        var candidate = string.IsNullOrWhiteSpace(path) ? Directory.GetCurrentDirectory() : path;
        return Path.GetFullPath(candidate);
    }
}

public sealed record CliReport(
    [property: JsonPropertyName("command")] string Command,
    [property: JsonPropertyName("timestamp")] string Timestamp,
    [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("sections")] IReadOnlyList<CliSection> Sections,
    [property: JsonPropertyName("findings")] IReadOnlyList<CliFinding> Findings);

public sealed record CliSection(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("items")] IReadOnlyList<CliItem> Items);

public sealed record CliItem(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("detail")] string? Detail);

public sealed record CliFinding(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("subject")] string Subject,
    [property: JsonPropertyName("message")] string Message);

public enum OutputFormat
{
    Text,
    Json,
    Markdown,
    Sarif
}

public enum GraphFormat
{
    Mermaid,
    Dot,
    CanvasJson
}

internal enum GraphStyle
{
    Relational,
    Pipeline,
    Events
}

internal enum GraphGroupBy
{
    Module,
    Feature
}

internal sealed class CliArguments
{
    private CliArguments()
    {
    }

    public List<string> Positionals { get; } = [];

    public OutputFormat Output { get; private set; } = OutputFormat.Json;

    public GraphFormat GraphFormat { get; private set; } = GraphFormat.Mermaid;

    public GraphStyle GraphStyle { get; private set; } = GraphStyle.Relational;

    public GraphGroupBy GroupBy { get; private set; } = GraphGroupBy.Feature;

    public string? OutputPath { get; private set; }

    public string Direction { get; private set; } = "TB";

    public bool Cluster { get; private set; }

    public bool Detail { get; private set; }

    public bool Help { get; private set; }

    public static CliArguments Parse(IEnumerable<string> rawArguments, string command)
    {
        var arguments = new CliArguments();
        var values = rawArguments.ToArray();

        for (var index = 0; index < values.Length; index++)
        {
            var value = values[index];

            switch (value)
            {
                case "-h":
                case "--help":
                    arguments.Help = true;
                    break;
                case "--detail":
                    arguments.Detail = true;
                    break;
                case "--cluster":
                    arguments.Cluster = true;
                    break;
                case "-o":
                    var outputValue = NextValue(values, ref index, value);
                    if (command == "graph" && !IsOutputFormat(outputValue))
                        arguments.OutputPath = outputValue;
                    else
                        arguments.Output = ParseOutput(outputValue);
                    break;
                case "--output":
                    arguments.Output = ParseOutput(NextValue(values, ref index, value));
                    break;
                case "--output-file":
                    arguments.OutputPath = NextValue(values, ref index, value);
                    break;
                case "-f":
                case "--format":
                    var formatValue = NextValue(values, ref index, value);
                    if (command == "assertions")
                    {
                        arguments.Output = ParseAssertionOutput(formatValue);
                    }
                    else
                    {
                        arguments.GraphFormat = ParseGraphFormat(formatValue);
                    }
                    break;
                case "--style":
                    arguments.GraphStyle = ParseGraphStyle(NextValue(values, ref index, value));
                    break;
                case "--group-by":
                    arguments.GroupBy = ParseGraphGroupBy(NextValue(values, ref index, value));
                    break;
                case "--direction":
                    arguments.Direction = ParseDirection(NextValue(values, ref index, value));
                    break;
                default:
                    arguments.Positionals.Add(value);
                    break;
            }
        }

        return arguments;
    }

    private static string NextValue(string[] values, ref int index, string option)
    {
        if (index + 1 >= values.Length)
        {
            throw new InvalidOperationException($"{option} requires a value.");
        }

        index++;
        return values[index];
    }

    private static OutputFormat ParseOutput(string value)
    {
        return value.ToLowerInvariant() switch
        {
            "text" => OutputFormat.Text,
            "json" => OutputFormat.Json,
            "markdown" or "md" => OutputFormat.Markdown,
            "sarif" => OutputFormat.Sarif,
            _ => throw new InvalidOperationException($"Unknown output format '{value}'.")
        };
    }

    private static bool IsOutputFormat(string value) => value.ToLowerInvariant() is "text" or "json" or "markdown" or "md" or "sarif";

    private static OutputFormat ParseAssertionOutput(string value)
    {
        return value.ToLowerInvariant() switch
        {
            "text" => OutputFormat.Text,
            "json" => OutputFormat.Json,
            _ => throw new InvalidOperationException("The assertions analyze format must be text or json.")
        };
    }

    private static GraphFormat ParseGraphFormat(string value)
    {
        return value.ToLowerInvariant() switch
        {
            "mermaid" => GraphFormat.Mermaid,
            "dot" => GraphFormat.Dot,
            "canvas-json" => GraphFormat.CanvasJson,
            _ => throw new InvalidOperationException($"Unknown graph format '{value}'.")
        };
    }

    private static string ParseDirection(string value)
    {
        return value.ToUpperInvariant() switch
        {
            "TB" => "TB",
            "LR" => "LR",
            _ => throw new InvalidOperationException("--direction accepts TB or LR.")
        };
    }

    private static GraphStyle ParseGraphStyle(string value)
    {
        return value.ToLowerInvariant() switch
        {
            "relational" or "bento" => GraphStyle.Relational,
            "pipeline" or "pipe" => GraphStyle.Pipeline,
            "events" => GraphStyle.Events,
            _ => throw new InvalidOperationException("--style accepts relational, pipeline, or events.")
        };
    }

    private static GraphGroupBy ParseGraphGroupBy(string value)
    {
        return value.ToLowerInvariant() switch
        {
            "module" => GraphGroupBy.Module,
            "feature" => GraphGroupBy.Feature,
            _ => throw new InvalidOperationException("--group-by accepts module or feature.")
        };
    }
}

internal static class AstraFlowScanner
{
    private static readonly (string Section, string Type, string Token)[] InspectionRules =
    [
        ("handlers", "request-handler", "IRequestHandler<"),
        ("behaviors", "pipeline-behavior", "IPipelineBehavior<"),
        ("handlers", "stream-handler", "IStreamRequestHandler<"),
        ("notifications", "notification-handler", "INotificationHandler<"),
        ("mappings", "mapping-rule", "IObjectMappingRule"),
        ("projections", "projection", "IProjection<")
    ];

    private static readonly (string Type, string Token, string Message)[] MigrationRules =
    [
        ("mediatr", "MediatR", "Review the request contracts and handlers for migration to AstraFlow.Mediator."),
        ("automapper", "AutoMapper", "Review mapping rules and profiles for migration to AstraFlow.Mapper or AstraFlow.Mapper.Conventions.")
    ];

    public static IReadOnlyList<CliSection> Inspect(string target, string category, bool includeDetail)
    {
        var files = EnumerateSourceFiles(target).ToArray();
        if (category == "streams")
        {
            var items = StreamInspection.FindAll(files, target, includeDetail).ToArray();
            return items.Length == 0 ? [] : [new CliSection("streams", items)];
        }

        var rules = InspectionRules
            .Where(rule => category == "all" || rule.Section == category)
            .ToArray();

        return rules
            .GroupBy(rule => rule.Section)
            .Select(group =>
            {
                var items = files
                    .SelectMany(file => FindItems(file, group, includeDetail))
                    .OrderBy(item => item.Id, StringComparer.Ordinal)
                    .ToArray();

                return new CliSection(group.Key, items);
            })
            .Where(section => section.Items.Count > 0)
            .ToArray();
    }

    public static IReadOnlyList<CliSection> ScanMigrationCandidates(string target)
    {
        var files = EnumerateSourceFiles(target)
            .Concat(EnumerateProjectFiles(target))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(file => file, StringComparer.Ordinal)
            .ToArray();
        var items = files
            .SelectMany(file => FindMigrationItems(file))
            .OrderBy(item => item.Id, StringComparer.Ordinal)
            .ThenBy(item => item.Source, StringComparer.Ordinal)
            .ThenBy(item => item.Type, StringComparer.Ordinal)
            .ToArray();

        return items.Length == 0 ? [] : [new CliSection("migration-candidates", items)];
    }

    private static IEnumerable<CliItem> FindItems(
        string file,
        IEnumerable<(string Section, string Type, string Token)> rules,
        bool includeDetail)
    {
        var lines = File.ReadLines(file).Select((text, index) => (Text: text, Line: index + 1));

        foreach (var line in lines)
        {
            foreach (var rule in rules)
            {
                if (line.Text.Contains(rule.Token, StringComparison.Ordinal))
                {
                    var id = $"{Path.GetFileName(file)}:{line.Line}:{rule.Type}";
                    var detail = includeDetail ? line.Text.Trim() : null;
                    yield return new CliItem(id, rule.Type, file, detail);
                }
            }
        }
    }

    private static IEnumerable<CliItem> FindMigrationItems(string file)
    {
        if (Path.GetExtension(file).Equals(".cs", StringComparison.OrdinalIgnoreCase))
        {
            var syntaxRoot = CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetCompilationUnitRoot();
            foreach (var rule in MigrationRules)
            {
                if (ReferencesMigrationNamespace(syntaxRoot, rule.Token))
                {
                    yield return new CliItem(Path.GetFileName(file), rule.Type, file, rule.Message);
                }
            }

            yield break;
        }

        var packageIds = ReadProjectPackageIds(file);
        foreach (var rule in MigrationRules)
        {
            if (packageIds.Any(packageId => IsMigrationPackage(packageId, rule.Token)))
            {
                yield return new CliItem(Path.GetFileName(file), rule.Type, file, rule.Message);
            }
        }
    }

    private static bool ReferencesMigrationNamespace(CompilationUnitSyntax syntaxRoot, string namespaceRoot)
    {
        return EnumerateSyntaxRoots(syntaxRoot).Any(root =>
            root.DescendantNodes()
                .OfType<UsingDirectiveSyntax>()
                .Any(usingDirective => usingDirective.Name is { } usingName
                    && string.Equals(
                        GetRootIdentifier(usingName),
                        namespaceRoot,
                        StringComparison.Ordinal))
            || root.DescendantNodes()
                .OfType<NameSyntax>()
                .Where(name => name is QualifiedNameSyntax or AliasQualifiedNameSyntax)
                .Any(name => !IsNamespaceDeclarationName(name)
                    && string.Equals(GetRootIdentifier(name), namespaceRoot, StringComparison.Ordinal))
            || root.DescendantNodes()
                .OfType<MemberAccessExpressionSyntax>()
                .Where(memberAccess => memberAccess.IsKind(SyntaxKind.SimpleMemberAccessExpression))
                .Any(memberAccess => string.Equals(
                    GetRootIdentifier(memberAccess),
                    namespaceRoot,
                    StringComparison.Ordinal)));
    }

    private static IEnumerable<CompilationUnitSyntax> EnumerateSyntaxRoots(CompilationUnitSyntax syntaxRoot)
    {
        var pendingRoots = new Stack<CompilationUnitSyntax>();
        var seenDisabledText = new HashSet<string>(StringComparer.Ordinal);
        pendingRoots.Push(syntaxRoot);

        while (pendingRoots.Count > 0)
        {
            var root = pendingRoots.Pop();
            yield return root;

            foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: true))
            {
                if (!trivia.IsKind(SyntaxKind.DisabledTextTrivia))
                {
                    continue;
                }

                var disabledText = trivia.ToFullString();
                if (seenDisabledText.Add(disabledText))
                {
                    pendingRoots.Push(CSharpSyntaxTree.ParseText(disabledText).GetCompilationUnitRoot());
                }
            }
        }
    }

    private static bool IsNamespaceDeclarationName(NameSyntax name)
    {
        var declaration = name.AncestorsAndSelf().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault();
        if (declaration is null)
        {
            return false;
        }

        var declarationSpan = declaration.Name.Span;
        var nameSpan = name.Span;
        return declarationSpan.Start <= nameSpan.Start && declarationSpan.End >= nameSpan.End;
    }

    private static string? GetRootIdentifier(SyntaxNode name)
    {
        return name switch
        {
            QualifiedNameSyntax qualified => GetRootIdentifier(qualified.Left),
            AliasQualifiedNameSyntax alias when alias.Alias.Identifier.ValueText == "global" =>
                GetRootIdentifier(alias.Name),
            AliasQualifiedNameSyntax => null,
            MemberAccessExpressionSyntax memberAccess
                when memberAccess.IsKind(SyntaxKind.SimpleMemberAccessExpression) =>
                GetRootIdentifier(memberAccess.Expression),
            MemberAccessExpressionSyntax => null,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            _ => null
        };
    }

    private static IReadOnlyList<string> ReadProjectPackageIds(string file)
    {
        try
        {
            return XDocument.Load(file)
                .Descendants()
                .Where(element => element.Name.LocalName is "PackageReference" or "PackageVersion")
                .SelectMany(element => new[]
                {
                    element.Attribute("Include")?.Value,
                    element.Attribute("Update")?.Value
                })
                .Where(packageId => !string.IsNullOrWhiteSpace(packageId))
                .Select(packageId => packageId!)
                .ToArray();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            return [];
        }
    }

    private static bool IsMigrationPackage(string packageId, string packageRoot)
    {
        return packageId.Equals(packageRoot, StringComparison.OrdinalIgnoreCase)
            || packageId.StartsWith($"{packageRoot}.", StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> EnumerateSourceFiles(string target)
    {
        return EnumerateFiles(target, "*.cs");
    }

    private static IEnumerable<string> EnumerateProjectFiles(string target)
    {
        return EnumerateFiles(target, "*.csproj")
            .Concat(EnumerateFiles(target, "*.props"))
            .Concat(EnumerateFiles(target, "*.targets"));
    }
    private static IEnumerable<string> EnumerateFiles(string target, string pattern)
    {
        if (File.Exists(target))
        {
            return Path.GetExtension(target).Equals(Path.GetExtension(pattern.Replace("*", "x")), StringComparison.OrdinalIgnoreCase)
                ? [target]
                : [];
        }

        if (!Directory.Exists(target))
        {
            return [];
        }

        return Directory.EnumerateFiles(target, pattern, SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                && !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));
    }
}

internal sealed record ReportSnapshot(IReadOnlySet<string> Items)
{
    public static ReportSnapshot Load(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var items = new SortedSet<string>(StringComparer.Ordinal);

        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("sections", out var sections) ||
            sections.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("CLI report sections must be an array.");
        }

        foreach (var section in sections.EnumerateArray())
        {
            var sectionName = section.GetProperty("name").GetString() ?? "unknown";

            foreach (var item in section.GetProperty("items").EnumerateArray())
            {
                var id = item.GetProperty("id").GetString() ?? "unknown";
                items.Add($"{sectionName}:{id}");
            }
        }

        return new ReportSnapshot(items);
    }
}

internal sealed record FlowManifestSnapshot(int SchemaVersion, string Scope, IReadOnlyDictionary<string, string> Items)
{
    public const int CurrentSchemaVersion = 1;

    public static bool IsManifest(JsonElement root)
    {
        return root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("format", out var format) &&
            format.ValueKind == JsonValueKind.String &&
            StringComparer.Ordinal.Equals(format.GetString(), "astraflow.flow-manifest");
    }

    public static bool HasManifestFields(JsonElement root)
    {
        return root.ValueKind == JsonValueKind.Object &&
            (root.TryGetProperty("format", out _) ||
                root.TryGetProperty("schemaVersion", out _) ||
                root.TryGetProperty("completeness", out _) ||
                root.TryGetProperty("scope", out _) ||
                root.TryGetProperty("registrations", out _) ||
                root.TryGetProperty("relationships", out _) ||
                root.TryGetProperty("mappingPlans", out _));
    }

    public static FlowManifestSnapshot Load(JsonElement root)
    {
        RequireObject(root, "root");
        if (!root.TryGetProperty("format", out var format) ||
            format.ValueKind != JsonValueKind.String ||
            !StringComparer.Ordinal.Equals(format.GetString(), "astraflow.flow-manifest"))
        {
            throw new InvalidOperationException("Flow manifest format must be 'astraflow.flow-manifest'.");
        }

        var schemaVersion = GetSchemaVersion(root);
        if (schemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidOperationException($"Flow manifest schema version {schemaVersion} is not supported; supported version: {CurrentSchemaVersion}.");
        }

        var completeness = RequireString(root, "completeness", "root");
        if (!StringComparer.Ordinal.Equals(completeness, "partial"))
        {
            throw new InvalidOperationException("Flow manifest completeness must be 'partial'.");
        }

        var scope = RequireString(root, "scope", "root");
        var items = new SortedDictionary<string, string>(StringComparer.Ordinal);
        AddRecords(root, "registrations", "registration", items, ValidateRegistration);
        AddRecords(root, "relationships", "relationship", items, ValidateRelationship);
        var plans = RequireArray(root, "mappingPlans", "root");
        var planIndex = 0;
        foreach (var plan in plans.EnumerateArray())
        {
            var path = $"mappingPlans[{planIndex}]";
            ValidateMappingPlan(plan, path);
            AddRecord(plan, "mapping-plan", items, "members");
            var members = RequireArray(plan, "members", path);
            var memberIndex = 0;
            foreach (var member in members.EnumerateArray())
            {
                var memberPath = $"{path}.members[{memberIndex}]";
                ValidateMappingMember(member, memberPath);
                AddRecord(member, "mapping-member", items);
                memberIndex++;
            }

            planIndex++;
        }

        return new FlowManifestSnapshot(schemaVersion, scope, items);
    }

    public static int GetSchemaVersion(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("schemaVersion", out var schemaVersion) ||
            schemaVersion.ValueKind != JsonValueKind.Number ||
            !schemaVersion.TryGetInt32(out var value))
        {
            throw new InvalidOperationException("Flow manifest schemaVersion must be an integer.");
        }

        return value;
    }

    private static void AddRecords(
        JsonElement root,
        string property,
        string kind,
        IDictionary<string, string> items,
        Action<JsonElement, string> validate)
    {
        var records = RequireArray(root, property, "root");
        var index = 0;
        foreach (var record in records.EnumerateArray())
        {
            var path = $"{property}[{index}]";
            validate(record, path);
            AddRecord(record, kind, items);
            index++;
        }
    }

    private static void ValidateRegistration(JsonElement record, string path)
    {
        RequireObject(record, path);
        _ = RequireString(record, "id", path);
        _ = RequireString(record, "category", path);
        _ = RequireString(record, "serviceType", path);
        _ = RequireOptionalString(record, "implementationType", path);
        _ = RequireString(record, "lifetime", path);
        _ = RequireOptionalInt32(record, "registrationOrder", path);
        ValidateProvenance(record, path);
        _ = RequireOptionalString(record, "name", path);
    }

    private static void ValidateRelationship(JsonElement record, string path)
    {
        RequireObject(record, path);
        _ = RequireString(record, "id", path);
        _ = RequireString(record, "kind", path);
        _ = RequireString(record, "source", path);
        _ = RequireString(record, "target", path);
        _ = RequireOptionalInt32(record, "order", path);
        ValidateProvenance(record, path);
    }

    private static void ValidateMappingPlan(JsonElement record, string path)
    {
        RequireObject(record, path);
        _ = RequireString(record, "id", path);
        _ = RequireString(record, "sourceType", path);
        _ = RequireString(record, "destinationType", path);
        ValidateProvenance(record, path);
    }

    private static void ValidateMappingMember(JsonElement record, string path)
    {
        RequireObject(record, path);
        _ = RequireString(record, "id", path);
        _ = RequireString(record, "destinationMember", path);
        _ = RequireOptionalString(record, "sourceMember", path);
        _ = RequireString(record, "decision", path);
    }

    private static void ValidateProvenance(JsonElement record, string path)
    {
        if (!record.TryGetProperty("provenance", out var provenance))
        {
            throw new InvalidOperationException($"Flow manifest {path}.provenance is required.");
        }

        RequireObject(provenance, $"{path}.provenance");
        _ = RequireString(provenance, "kind", $"{path}.provenance");
        _ = RequireString(provenance, "confidence", $"{path}.provenance");
    }

    private static JsonElement RequireArray(JsonElement parent, string property, string path)
    {
        if (!parent.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException($"Flow manifest {path}.{property} must be an array.");
        }

        return value;
    }

    private static string RequireString(JsonElement parent, string property, string path)
    {
        if (!parent.TryGetProperty(property, out var value) ||
            value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new InvalidOperationException($"Flow manifest {path}.{property} must be a non-empty string.");
        }

        return value.GetString()!;
    }

    private static string? RequireOptionalString(JsonElement parent, string property, string path)
    {
        if (!parent.TryGetProperty(property, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException($"Flow manifest {path}.{property} must be a string or null.");
        }

        return value.GetString();
    }

    private static int? RequireOptionalInt32(JsonElement parent, string property, string path)
    {
        if (!parent.TryGetProperty(property, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result))
        {
            throw new InvalidOperationException($"Flow manifest {path}.{property} must be an integer or null.");
        }

        return result;
    }

    private static void RequireObject(JsonElement value, string path)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"Flow manifest {path} must be an object.");
        }
    }

    private static void AddRecord(
        JsonElement record,
        string kind,
        IDictionary<string, string> items,
        string? omittedProperty = null)
    {
        var id = record.GetProperty("id").GetString()!;
        var key = $"{kind}:{id}";
        if (!items.TryAdd(key, Canonicalize(record, omittedProperty)))
            throw new InvalidOperationException($"Flow manifest contains duplicate {kind} id '{id}'.");
    }

    private static string Canonicalize(JsonElement element, string? omittedProperty = null)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => "{" + string.Join(",", element.EnumerateObject()
                .Where(property => !StringComparer.Ordinal.Equals(property.Name, omittedProperty))
                .OrderBy(property => property.Name, StringComparer.Ordinal)
                .Select(property => JsonSerializer.Serialize(property.Name) + ":" + Canonicalize(property.Value))) + "}",
            JsonValueKind.Array => "[" + string.Join(",", element.EnumerateArray().Select(item => Canonicalize(item))) + "]",
            _ => element.GetRawText()
        };
    }
}

internal static class TextFormatter
{
    public static string Format(CliReport report)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"{report.Command}: {report.Status}");
        builder.AppendLine($"path: {report.Path}");

        foreach (var section in report.Sections)
        {
            builder.AppendLine($"{section.Name}: {section.Items.Count}");
        }

        foreach (var finding in report.Findings)
        {
            builder.AppendLine($"{finding.Severity} {finding.Code}: {finding.Message}");
        }

        return builder.ToString().TrimEnd();
    }
}

internal static class MarkdownFormatter
{
    public static string Format(CliReport report)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"# AstraFlow {report.Command} report");
        builder.AppendLine();
        builder.AppendLine($"- Status: `{report.Status}`");
        builder.AppendLine($"- Path: `{report.Path}`");
        builder.AppendLine($"- Timestamp: `{report.Timestamp}`");
        builder.AppendLine();

        foreach (var section in report.Sections)
        {
            builder.AppendLine($"## {section.Name}");
            builder.AppendLine();
            builder.AppendLine("| Type | Source | Detail |");
            builder.AppendLine("| --- | --- | --- |");

            foreach (var item in section.Items)
            {
                var label = (section.Name, item.Type) switch
                {
                    ("migration-candidates", "mediatr") => "Request dispatch",
                    ("migration-candidates", "automapper") => "Object mapping",
                    _ => item.Type
                };
                builder.AppendLine($"| `{EscapeMarkdown(label)}` | `{EscapeMarkdown(item.Source)}` | `{EscapeMarkdown(item.Detail ?? item.Id)}` |");
            }

            builder.AppendLine();
        }

        if (report.Findings.Count > 0)
        {
            builder.AppendLine("## Findings");
            builder.AppendLine();
            builder.AppendLine("| Severity | Code | Subject | Message |");
            builder.AppendLine("| --- | --- | --- | --- |");

            foreach (var finding in report.Findings)
            {
                builder.AppendLine($"| `{finding.Severity}` | `{finding.Code}` | `{finding.Subject}` | {EscapeMarkdown(finding.Message)} |");
            }
        }

        return builder.ToString().TrimEnd();
    }

    private static string EscapeMarkdown(string value)
    {
        return value.Replace("|", "\\|", StringComparison.Ordinal).Replace("`", "&#96;", StringComparison.Ordinal);
    }
}

internal static class SarifFormatter
{
    public static string Format(CliReport report)
    {
        var rules = report.Findings
            .Select(finding => new
            {
                id = finding.Code,
                name = finding.Code,
                shortDescription = new { text = finding.Message }
            })
            .DistinctBy(rule => rule.id)
            .ToArray();
        var results = report.Findings.Select(finding => new
        {
            ruleId = finding.Code,
            level = ToSarifLevel(finding.Severity),
            message = new { text = finding.Message },
            locations = new[]
            {
                new
                {
                    physicalLocation = new
                    {
                        artifactLocation = new { uri = finding.Subject }
                    }
                }
            }
        });
        var sarif = new
        {
            version = "2.1.0",
            runs = new[]
            {
                new
                {
                    tool = new
                    {
                        driver = new
                        {
                            name = "AstraFlow.Cli",
                            informationUri = "https://github.com/seifmoustafa/AstraFlow",
                            rules
                        }
                    },
                    results
                }
            }
        };

        return JsonSerializer.Serialize(sarif, ProgramJson.Options);
    }

    private static string ToSarifLevel(string severity)
    {
        return severity switch
        {
            "fatal" or "error" => "error",
            "warning" => "warning",
            _ => "note"
        };
    }
}

internal static class GraphFormatter
{
    private sealed record Chain(string Id, string Module, string Feature, string Request, string Handler, string Response, string ReturnType, string? Signature, string Source, int? Line);

    private sealed record CanvasCluster(string Id, string Label, string Type, IReadOnlyList<CanvasCluster> Clusters);

    private sealed record CanvasNode(string Id, string ClusterId, string Type, string Label, string Module, string Feature, string Source, int? Line, string? Signature, string? ReturnType, CanvasPorts Ports);

    private sealed record CanvasPorts(IReadOnlyList<string>? In, IReadOnlyList<string>? Out);

    private sealed record CanvasEdge(string Id, string From, string FromPort, string To, string ToPort, string Kind);

    private sealed record CanvasStats(int Modules, int Features, int Chains, int Handlers, int Events, int Mappings);

    private sealed record CanvasDocument(string Version, string GeneratedAt, string Scope, CanvasStats Stats, IReadOnlyList<CanvasCluster> Clusters, IReadOnlyList<CanvasNode> Nodes, IReadOnlyList<CanvasEdge> Edges);

    public static string ToMermaid(CliReport report, string direction, bool cluster)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"flowchart {direction}");
        builder.AppendLine("  root[AstraFlow]");

        foreach (var section in report.Sections)
        {
            var sectionId = "section_" + Sanitize(section.Name);

            if (cluster)
            {
                builder.AppendLine($"  subgraph cluster_{sectionId}[\"{EscapeLabel(section.Name)}\"]");
            }

            builder.AppendLine($"  root --> {sectionId}");

            foreach (var item in section.Items)
            {
                builder.AppendLine($"  {sectionId} --> {Sanitize(item.Id)}[{EscapeLabel(item.Type)}]");
            }

            if (cluster)
            {
                builder.AppendLine("  end");
            }
        }

        return builder.ToString().TrimEnd();
    }

    public static string ToRelationalMermaid(CliReport report, string direction, GraphGroupBy groupBy)
    {
        var chains = BuildChains(report);
        var builder = new StringBuilder();
        builder.AppendLine($"flowchart {direction}");
        var counter = 0;
        foreach (var module in chains.GroupBy(chain => chain.Module, StringComparer.Ordinal))
        {
            var moduleId = "cluster_module_" + Sanitize(module.Key);
            builder.AppendLine($"  subgraph {moduleId}[\"{EscapeLabel(module.Key)} Module\"]");
            if (groupBy == GraphGroupBy.Module)
            {
                builder.AppendLine("    direction LR");
                foreach (var chain in module)
                    AppendRelationalChain(builder, chain, ref counter);
            }
            else
            {
                builder.AppendLine("    direction TB");
                foreach (var feature in module.GroupBy(chain => chain.Feature, StringComparer.Ordinal))
                {
                    var featureId = moduleId + "_feature_" + Sanitize(feature.Key);
                    builder.AppendLine($"    subgraph {featureId}[\"{EscapeLabel(feature.Key)} Operations\"]");
                    builder.AppendLine("      direction LR");
                    foreach (var chain in feature)
                        AppendRelationalChain(builder, chain, ref counter);
                    builder.AppendLine("    end");
                }
            }
            builder.AppendLine("  end");
        }
        return builder.ToString().TrimEnd();
    }

    private static void AppendRelationalChain(StringBuilder builder, Chain chain, ref int counter)
    {
        counter++;
        var requestId = $"request_{counter}";
        var handlerId = $"handler_{counter}";
        var responseId = $"response_{counter}";
        var kind = chain.Request.EndsWith("Query", StringComparison.OrdinalIgnoreCase) ? "QRY" : "CMD";
        builder.AppendLine($"      {requestId}[\"{kind}: {EscapeLabel(chain.Request)}\"] --> {handlerId}[\"{EscapeLabel(chain.Handler)}\"] --> {responseId}[\"{EscapeLabel(chain.Response)}\"]");
    }

    public static string ToPipelineMermaid(CliReport report)
    {
        var builder = new StringBuilder("flowchart LR\n");
        var stageDefinitions = new (string Id, string Label, string Section)[]
        {
            ("dispatch", "1. Inbound Dispatch", "handlers"),
            ("behaviors", "2. Pipeline Behaviors", "behaviors"),
            ("execution", "3. Core Execution", "handlers"),
            ("outbox", "4. Domain Events / Outbox", "notifications"),
            ("projections", "5. Projections & Mappers", "projections")
        };
        foreach (var stage in stageDefinitions)
        {
            builder.AppendLine($"  subgraph cluster_stage_{stage.Id}[\"{EscapeLabel(stage.Label)}\"]");
            var items = report.Sections.Where(section => section.Name == stage.Section).SelectMany(section => section.Items).ToArray();
            if (stage.Id == "dispatch" || stage.Id == "execution")
                items = items.Where(item => TryGetItemGenericArguments(item, "IRequestHandler", out _)).ToArray();
            if (stage.Id == "projections")
                items = items.Concat(report.Sections.Where(section => section.Name == "mappings").SelectMany(section => section.Items)).ToArray();
            if (items.Length == 0)
                builder.AppendLine($"    {stage.Id}_0[\"No {stage.Label.ToLowerInvariant()} found\"]");
            foreach (var (item, index) in items.Select((item, index) => (item, index)))
            {
                var id = stage.Id + "_" + index;
                var label = stage.Id switch
                {
                    "dispatch" when TryGetItemGenericArguments(item, "IRequestHandler", out var requestArgs) && requestArgs.Count > 0 => requestArgs[0],
                    "execution" => TypeName(item.Id),
                    "outbox" when TryGetItemGenericArguments(item, "INotificationHandler", out var eventArgs) && eventArgs.Count > 0 => eventArgs[0],
                    "projections" => TypeName(item.Id),
                    _ => item.Detail ?? item.Type
                };
                builder.AppendLine($"    {id}[\"{EscapeLabel(label)}\"]");
            }
            builder.AppendLine("  end");
        }
        builder.AppendLine("  dispatch_0 --> behaviors_0 --> execution_0 --> outbox_0");
        builder.AppendLine("  execution_0 --> projections_0");
        return builder.ToString().TrimEnd();
    }

    public static string ToEventsMermaid(CliReport report)
    {
        var builder = new StringBuilder("flowchart LR\n  publisher[\"Notification Publishers\"]\n");
        var items = report.Sections.FirstOrDefault(section => section.Name == "notifications")?.Items ?? [];
        foreach (var (item, index) in items.Select((item, index) => (item, index)))
        {
            var eventType = TryGetItemGenericArguments(item, "INotificationHandler", out var args) && args.Count > 0 ? args[0] : item.Type;
            var eventId = "event_" + index;
            var handlerId = "subscriber_" + index;
            builder.AppendLine($"  {eventId}[\"{EscapeLabel(eventType)}\"]");
            builder.AppendLine($"  {handlerId}[\"{EscapeLabel(TypeName(item.Id))}\"]");
            builder.AppendLine($"  publisher --> {eventId} --> {handlerId}");
        }
        return builder.ToString().TrimEnd();
    }

    public static string ToCanvasJson(CliReport report, DateTimeOffset timestamp)
    {
        var chains = BuildChains(report);
        var allItems = report.Sections.SelectMany(section => section.Items).ToArray();
        var clusterKeys = allItems.Select(item => GetModuleAndFeature(item.Source)).Distinct().ToArray();
        var clusters = clusterKeys.GroupBy(location => location.Module, StringComparer.Ordinal).Select(module => new CanvasCluster(
            "cluster_module_" + Sanitize(module.Key), module.Key + " Module", "module",
            module.GroupBy(location => location.Feature, StringComparer.Ordinal).Select(feature => new CanvasCluster(
                "cluster_module_" + Sanitize(module.Key) + "_feature_" + Sanitize(feature.Key),
                feature.Key + " Operations", "feature", Array.Empty<CanvasCluster>())).ToArray())).ToArray();
        var nodes = new List<CanvasNode>();
        var edges = new List<CanvasEdge>();
        foreach (var (chain, index) in chains.Select((chain, index) => (chain, index)))
        {
            var clusterId = "cluster_module_" + Sanitize(chain.Module) + "_feature_" + Sanitize(chain.Feature);
            var requestId = "request_" + index;
            var handlerId = "handler_" + index;
            var responseId = "response_" + index;
            var requestKind = chain.Request.EndsWith("Query", StringComparison.OrdinalIgnoreCase) ? "query" : "command";
            nodes.Add(new CanvasNode(requestId, clusterId, requestKind, chain.Request, chain.Module, chain.Feature, chain.Source, null, null, null,
                new CanvasPorts(null, ["port_" + requestId + "_out"])));
            nodes.Add(new CanvasNode(handlerId, clusterId, "handler", chain.Handler, chain.Module, chain.Feature, chain.Source, chain.Line,
                chain.Signature, chain.ReturnType, new CanvasPorts(["port_" + handlerId + "_in"], ["port_" + handlerId + "_out"])));
            nodes.Add(new CanvasNode(responseId, clusterId, "response", chain.Response, chain.Module, chain.Feature, chain.Source, null, null, chain.Response,
                new CanvasPorts(["port_" + responseId + "_in"], null)));
            edges.Add(new CanvasEdge("edge_" + index + "_dispatch", requestId, "port_" + requestId + "_out", handlerId, "port_" + handlerId + "_in", "dispatch"));
            edges.Add(new CanvasEdge("edge_" + index + "_outcome", handlerId, "port_" + handlerId + "_out", responseId, "port_" + responseId + "_in", "outcome"));
        }
        var notificationItems = report.Sections.Where(section => section.Name == "notifications").SelectMany(section => section.Items).ToArray();
        foreach (var (item, index) in notificationItems.Select((item, index) => (item, index)))
        {
            var (module, feature) = GetModuleAndFeature(item.Source);
            var clusterId = "cluster_module_" + Sanitize(module) + "_feature_" + Sanitize(feature);
            var eventType = TryGetItemGenericArguments(item, "INotificationHandler", out var args) && args.Count > 0 ? args[0] : "UnknownNotification";
            var eventId = "event_" + index;
            var handlerId = "event_handler_" + index;
            nodes.Add(new CanvasNode(eventId, clusterId, "event", eventType, module, feature, item.Source, null, eventType, null,
                new CanvasPorts(null, ["port_" + eventId + "_out"])));
            nodes.Add(new CanvasNode(handlerId, clusterId, "notification-handler", TypeName(item.Id), module, feature, item.Source,
                ParseLineNumber(item.Id), item.Detail, null, new CanvasPorts(["port_" + handlerId + "_in"], null)));
            edges.Add(new CanvasEdge("edge_event_" + index, eventId, "port_" + eventId + "_out", handlerId, "port_" + handlerId + "_in", "notification"));
        }
        foreach (var (item, index) in report.Sections.Where(section => section.Name == "mappings").SelectMany(section => section.Items).Select((item, index) => (item, index)))
        {
            var (module, feature) = GetModuleAndFeature(item.Source);
            var clusterId = "cluster_module_" + Sanitize(module) + "_feature_" + Sanitize(feature);
            var mappingId = "mapping_" + index;
            nodes.Add(new CanvasNode(mappingId, clusterId, "mapping", TypeName(item.Id), module, feature, item.Source,
                ParseLineNumber(item.Id), item.Detail, null, new CanvasPorts(null, null)));
        }
        foreach (var (item, index) in report.Sections.Where(section => section.Name == "projections").SelectMany(section => section.Items).Select((item, index) => (item, index)))
        {
            var (module, feature) = GetModuleAndFeature(item.Source);
            var clusterId = "cluster_module_" + Sanitize(module) + "_feature_" + Sanitize(feature);
            if (!TryGetItemGenericArguments(item, "IProjection", out var arguments) || arguments.Count < 2)
            {
                var id = "projection_" + index;
                nodes.Add(new CanvasNode(id, clusterId, "projection", TypeName(item.Id), module, feature, item.Source,
                    ParseLineNumber(item.Id), item.Detail, null, new CanvasPorts(null, null)));
                continue;
            }
            var sourceId = "projection_source_" + index;
            var projectionId = "projection_" + index;
            var destinationId = "projection_target_" + index;
            nodes.Add(new CanvasNode(sourceId, clusterId, "projection-source", arguments[0], module, feature, item.Source, null, null, null,
                new CanvasPorts(null, ["port_" + sourceId + "_out"])));
            nodes.Add(new CanvasNode(projectionId, clusterId, "projection", TypeName(item.Id), module, feature, item.Source,
                ParseLineNumber(item.Id), item.Detail, arguments[1], new CanvasPorts(["port_" + projectionId + "_in"], ["port_" + projectionId + "_out"])));
            nodes.Add(new CanvasNode(destinationId, clusterId, "projection-target", arguments[1], module, feature, item.Source, null, null, arguments[1],
                new CanvasPorts(["port_" + destinationId + "_in"], null)));
            edges.Add(new CanvasEdge("edge_projection_in_" + index, sourceId, "port_" + sourceId + "_out", projectionId, "port_" + projectionId + "_in", "projection-input"));
            edges.Add(new CanvasEdge("edge_projection_out_" + index, projectionId, "port_" + projectionId + "_out", destinationId, "port_" + destinationId + "_in", "projection-output"));
        }
        var eventCount = notificationItems.Select(item =>
                TryGetItemGenericArguments(item, "INotificationHandler", out var args) && args.Count > 0 ? args[0] : item.Id)
            .Distinct(StringComparer.Ordinal).Count();
        var mappingCount = report.Sections.Where(section => section.Name is "mappings" or "projections").Sum(section => section.Items.Count);
        var doc = new CanvasDocument("2.3.0", timestamp.ToUniversalTime().ToString("O"), report.Path,
            new CanvasStats(clusters.Length, clusterKeys.Select(location => location.Module + "\0" + location.Feature).Distinct(StringComparer.Ordinal).Count(),
                chains.Count, chains.Count, eventCount, mappingCount),
            clusters, nodes, edges);
        return JsonSerializer.Serialize(doc, ProgramJson.Options);
    }

    private static List<Chain> BuildChains(CliReport report)
    {
        var items = report.Sections.Where(section => section.Name == "handlers").SelectMany(section => section.Items);
        var chains = new List<Chain>();
        foreach (var item in items)
        {
            if (!TryGetItemGenericArguments(item, "IRequestHandler", out var arguments) || arguments.Count < 2)
                continue;
            var request = arguments[0];
            var response = UnwrapResult(arguments[1]);
            var source = item.Source;
            var (module, feature) = GetModuleAndFeature(source);
            var line = ParseLineNumber(item.Id);
            chains.Add(new Chain(item.Id, module, feature, request, TypeName(item.Id), response, arguments[1], item.Detail, source, line));
        }
        return chains;
    }

    private static bool TryGetItemGenericArguments(CliItem item, string contract, out List<string> arguments)
    {
        if (TryGetGenericArguments(item.Detail, contract, out arguments))
            return true;
        if (!File.Exists(item.Source))
        {
            arguments = [];
            return false;
        }
        var lineNumber = ParseLineNumber(item.Id);
        if (lineNumber is null)
        {
            arguments = [];
            return false;
        }
        var lines = File.ReadAllLines(item.Source);
        var start = Math.Clamp(lineNumber.Value - 1, 0, Math.Max(0, lines.Length - 1));
        return TryGetGenericArguments(string.Join("\n", lines.Skip(start).Take(32)), contract, out arguments);
    }

    private static (string Module, string Feature) GetModuleAndFeature(string source)
    {
        var segments = source.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var moduleIndex = Array.FindIndex(segments, segment => segment.Equals("Modules", StringComparison.OrdinalIgnoreCase));
        var module = moduleIndex >= 0 && moduleIndex + 1 < segments.Length ? segments[moduleIndex + 1] : "Core";
        var featureIndex = Array.FindIndex(segments, segment => segment.Equals("Features", StringComparison.OrdinalIgnoreCase));
        var feature = featureIndex >= 0 && featureIndex + 1 < segments.Length
            ? segments[featureIndex + 1]
            : segments.Length > 1 ? segments[^2] : "General";
        return (module, feature);
    }

    private static int? ParseLineNumber(string id) =>
        int.TryParse(id.Split(':').ElementAtOrDefault(1), out var line) ? line : null;

    private static bool TryGetGenericArguments(string? text, string contract, out List<string> arguments)
    {
        arguments = [];
        if (string.IsNullOrEmpty(text)) return false;
        var start = text.IndexOf(contract + "<", StringComparison.Ordinal);
        if (start < 0) return false;
        start += contract.Length + 1;
        var depth = 1;
        var argumentStart = start;
        for (var index = start; index < text.Length; index++)
        {
            if (text[index] == '<') depth++;
            else if (text[index] == '>')
            {
                depth--;
                if (depth == 0)
                {
                    arguments.Add(text[argumentStart..index].Trim());
                    return true;
                }
            }
            else if (text[index] == ',' && depth == 1)
            {
                arguments.Add(text[argumentStart..index].Trim());
                argumentStart = index + 1;
            }
        }
        arguments.Clear();
        return false;
    }

    private static string UnwrapResult(string type)
    {
        return TryGetGenericArguments(type, "Result", out var arguments) && arguments.Count == 1 ? arguments[0] : type;
    }

    private static string TypeName(string id)
    {
        var name = id.Split(':')[0].Split('.')[0];
        return name.EndsWith("Handler", StringComparison.Ordinal) ? name : name + " Handler";
    }

    public static string ToDot(CliReport report, bool cluster)
    {
        var builder = new StringBuilder();
        builder.AppendLine("digraph AstraFlow {");
        builder.AppendLine("  root [label=\"AstraFlow\"];");

        foreach (var section in report.Sections)
        {
            var sectionId = Sanitize(section.Name);

            if (cluster)
            {
                builder.AppendLine($"  subgraph cluster_{sectionId} {{");
                builder.AppendLine($"    label=\"{EscapeLabel(section.Name)}\";");
            }

            builder.AppendLine($"  {sectionId} [label=\"{EscapeLabel(section.Name)}\"];");
            builder.AppendLine($"  root -> {sectionId};");

            foreach (var item in section.Items)
            {
                var itemId = Sanitize(item.Id);
                builder.AppendLine($"  {itemId} [label=\"{EscapeLabel(item.Type)}\"];");
                builder.AppendLine($"  {sectionId} -> {itemId};");
            }

            if (cluster)
            {
                builder.AppendLine("  }");
            }
        }

        builder.AppendLine("}");
        return builder.ToString().TrimEnd();
    }

    private static string Sanitize(string value)
    {
        var builder = new StringBuilder();

        foreach (var character in value)
        {
            builder.Append(char.IsLetterOrDigit(character) ? character : '_');
        }

        return builder.ToString();
    }

    private static string EscapeLabel(string value)
    {
        return value.Replace("&", "&amp;", StringComparison.Ordinal).Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("[", "&#91;", StringComparison.Ordinal).Replace("]", "&#93;", StringComparison.Ordinal);
    }
}

internal static class ProgramJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
}

internal sealed record CliResult(int ExitCode, string Output, string? Error)
{
    public static CliResult Success(string output, int exitCode = 0)
    {
        return new CliResult(exitCode, output, null);
    }

    public static CliResult Fail(string error)
    {
        return new CliResult(1, string.Empty, error);
    }
}

internal static class CliHelp
{
    public const string Text = """
        AstraFlow CLI

        Usage:
          astraflow inspect [handlers|streams|notifications|mappings|projections] [path] [--detail] [-o json|markdown|sarif|text]
          astraflow validate [path] [-o json|markdown|sarif|text]
          astraflow report [path] [-o json|markdown|sarif|text]
          astraflow diff <before.json> <after.json> [-o json|markdown|text]
          astraflow graph [path] [--style relational|pipeline|events] [--group-by module|feature] [-f|--format mermaid|dot|canvas-json] [--direction TB|LR] [-o graph.json]
          astraflow scan [path] [-o json|markdown|text]
          astraflow assertions analyze [path] [--format text|json]
          astraflow feature inspect [directory]
          astraflow feature add Name [directory] [--preset minimal|mvc|worker|library|slice|crud] [--check|--write|--restore-missing]
          astraflow doctor [directory]
          astraflow explain RequestName [directory]
        """;

    public static string For(string command)
    {
        return command switch
        {
            "inspect" => "Usage: astraflow inspect [handlers|streams|notifications|mappings|projections] [path] [--detail] [-o json|markdown|sarif|text]",
            "validate" => "Usage: astraflow validate [path] [-o json|markdown|sarif|text]",
            "report" => "Usage: astraflow report [path] [-o json|markdown|sarif|text]",
            "diff" => "Usage: astraflow diff <before.json> <after.json> [-o json|markdown|text]",
            "graph" => "Usage: astraflow graph [path] [--style relational|pipeline|events] [--group-by module|feature] [-f|--format mermaid|dot|canvas-json] [--direction TB|LR] [-o graph.json]",
            "scan" => "Usage: astraflow scan [path] [-o json|markdown|text]",
            "assertions" => "Usage: astraflow assertions analyze [C# file|project|solution|directory] [--format text|json]",
            _ => Text
        };
    }
}

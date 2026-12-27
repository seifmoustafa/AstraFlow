using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AstraFlow.Cli;

internal static class FeatureCommand
{
    private const string Usage = "astraflow feature inspect [directory]\nastraflow feature add Name [directory] [--write]";
    private static readonly string[] Files =
        ["Api/Api.csproj", "Api/Program.cs", "Api/Feature.cs", "Tests/Tests.csproj", "Tests/FeatureTests.cs"];

    internal static CliResult Run(string[] args)
    {
        if (args is ["--help" or "-h"]) return CliResult.Success(Usage);
        var write = args is [.., "--write"];
        if (write) args = args[..^1];
        if (args.Any(a => a.StartsWith('-') || string.IsNullOrWhiteSpace(a))) return CliResult.Fail(Usage);

        return args switch
        {
            ["inspect"] when !write => Inspect("."),
            ["inspect", var root] when !write => Inspect(root),
            ["add", var name] => Add(name, ".", write),
            ["add", var name, var root] => Add(name, root, write),
            _ => CliResult.Fail(Usage)
        };
    }

    private static CliResult Add(string name, string root, bool write)
    {
        if (!Regex.IsMatch(name, @"\A[A-Z][a-zA-Z0-9]{0,63}\z", RegexOptions.CultureInvariant)
            || Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return CliResult.Fail("Use 1–64 ASCII letters or digits, starting with an uppercase letter. Avoid reserved device names.");

        var parent = new DirectoryInfo(root);
        if (!parent.Exists) return CliResult.Fail("Choose an existing parent directory.");
        for (var dir = parent; dir != null; dir = dir.Parent)
            if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
                return CliResult.Fail("Choose a directory without symbolic links or junctions.");

        var destination = Path.Combine(parent.FullName, name);
        if (Directory.Exists(destination) || File.Exists(destination))
            return CliResult.Fail("Destination already exists. Choose a new name or directory.");

        var listing = string.Join(Environment.NewLine, Files.Select(f => $"{name}/{f}"));
        if (!write) return CliResult.Success($"Preview only. Pass --write to create:{Environment.NewLine}{listing}");

        var stage = Directory.CreateDirectory(Path.Combine(parent.FullName, $".astraflow-{Guid.NewGuid():N}"));
        try
        {
            foreach (var file in Files)
            {
                var path = Path.Combine(stage.FullName, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var reader = new StreamReader(typeof(FeatureCommand).Assembly
                    .GetManifestResourceStream("Starter." + Path.GetFileName(file))
                    ?? throw new InvalidOperationException("Missing starter resource."));
                File.WriteAllText(path, reader.ReadToEnd()
                    .Replace("__Feature__", name, StringComparison.Ordinal)
                    .Replace("__Version__", typeof(FeatureCommand).Assembly.GetName().Version!.ToString(3), StringComparison.Ordinal));
            }
            Directory.Move(stage.FullName, destination);
        }
        catch
        {
            if (Directory.Exists(stage.FullName)) stage.Delete(recursive: true);
            throw;
        }
        return CliResult.Success(listing);
    }

    private static CliResult Inspect(string root)
    {
        if (!Directory.Exists(root)) return CliResult.Fail("Choose an existing source directory.");
        var lines = new List<string> { "Partial syntax inventory. Verify binding, validation and registration manually." };
        foreach (var file in Sources(root).Order(StringComparer.Ordinal))
        {
            var syntax = CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot();
            foreach (var type in syntax.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                var owner = type.Identifier.ValueText;
                foreach (var contract in type.BaseList?.Types ?? default)
                {
                    var generic = contract.Type.DescendantNodesAndSelf().OfType<GenericNameSyntax>().FirstOrDefault();
                    if (generic?.Identifier.ValueText is "AbstractValidator" or "IRequest" or "IRequestHandler" or "IStreamRequest" or "IStreamRequestHandler")
                        lines.Add($"{owner} implements {generic.Identifier.ValueText}");
                }
                foreach (var attribute in type.DescendantNodes().OfType<AttributeSyntax>())
                {
                    if (attribute.FirstAncestorOrSelf<TypeDeclarationSyntax>() != type) continue;
                    var member = attribute.Parent?.Parent switch
                    {
                        PropertyDeclarationSyntax p => p.Identifier.ValueText,
                        ParameterSyntax p => p.Identifier.ValueText,
                        _ => null
                    };
                    var rule = attribute.Name.GetLastToken().ValueText;
                    if (member != null && rule is "MaxLength" or "StringLength" or "MinLength")
                        lines.Add($"{owner}.{member} {rule}({Limit(attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression)})");
                }
                foreach (var call in type.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (call.FirstAncestorOrSelf<TypeDeclarationSyntax>() != type ||
                        call.Expression is not MemberAccessExpressionSyntax access ||
                        access.Name.Identifier.ValueText is not ("MaximumLength" or "MinimumLength")) continue;
                    var chain = access.Expression as InvocationExpressionSyntax;
                    while (chain?.Expression is MemberAccessExpressionSyntax step)
                        chain = step.Expression as InvocationExpressionSyntax;
                    if (chain?.Expression is IdentifierNameSyntax { Identifier.ValueText: "RuleFor" }
                        && chain.ArgumentList.Arguments.FirstOrDefault()?.Expression is SimpleLambdaExpressionSyntax
                        { Body: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax } field })
                        lines.Add($"{owner}.{field.Name.Identifier.ValueText} {access.Name.Identifier.ValueText}({Limit(call.ArgumentList.Arguments.FirstOrDefault()?.Expression)})");
                }
            }
        }
        return CliResult.Success(string.Join(Environment.NewLine, lines));
    }

    private static string Limit(ExpressionSyntax? value) =>
        value is LiteralExpressionSyntax { Token.Value: int length } ? length.ToString(System.Globalization.CultureInfo.InvariantCulture) : "?";

    private static IEnumerable<string> Sources(string root)
    {
        var options = new EnumerationOptions { IgnoreInaccessible = false, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var path in Directory.EnumerateFiles(root, "*.cs", options)) yield return path;
        foreach (var dir in Directory.EnumerateDirectories(root, "*", options))
        {
            var name = Path.GetFileName(dir);
            if (name.StartsWith('.') || name is "bin" or "obj" or "node_modules") continue;
            foreach (var path in Sources(dir)) yield return path;
        }
    }
}

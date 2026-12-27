using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AstraFlow.Cli;

internal static class FeatureCommand
{
    internal const string Usage = "astraflow feature inspect [directory]\nastraflow feature add Name [directory] [--preset minimal|mvc|library|worker|slice|crud] [--check|--write|--restore-missing]";

    internal static CliResult Run(string[] args)
    {
        if (args is ["--help" or "-h"]) return CliResult.Success(Usage);
        var write = args is [.., "--write"];
        var check = args is [.., "--check"];
        var restore = args is [.., "--restore-missing"];
        if (write || check || restore) args = args[..^1];
        else if (args is ["inspect"]) return Inspect(".");
        else if (args is ["inspect", var path] && !path.StartsWith('-')) return Inspect(path);
        var preset = "minimal";
        if (args is [.., "--preset", var selected])
        {
            preset = selected;
            args = args[..^2];
        }
        if (args.Any(a => a.StartsWith('-') || string.IsNullOrWhiteSpace(a))) return CliResult.Fail(Usage);

        return args switch
        {
            ["add", var name] => Add(name, ".", preset, write, check, restore),
            ["add", var name, var root] => Add(name, root, preset, write, check, restore),
            _ => CliResult.Fail(Usage)
        };
    }

    private static CliResult Add(string name, string root, string preset, bool write, bool check, bool restore)
    {
        if (!Regex.IsMatch(name, @"\A[A-Z][a-zA-Z0-9]{0,63}\z", RegexOptions.CultureInvariant)
            || Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return CliResult.Fail("Use 1–64 ASCII letters or digits, starting with an uppercase letter. Avoid reserved device names.");

        if (preset == "slice" && name is "Input" or "Output" or "Task" or "CancellationToken" or "IFeature")
            return CliResult.Fail("Choose a feature name distinct from the generated slice types and their dependencies.");

        var parent = new DirectoryInfo(root);
        if (!parent.Exists) return CliResult.Fail("Choose an existing parent directory.");
        for (var dir = parent; dir != null; dir = dir.Parent)
            if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
                return CliResult.Fail("Choose a directory without symbolic links or junctions.");

        var destination = Path.Combine(parent.FullName, name);
        var files = Starter.Render(name, preset);
        if (restore)
        {
            if (!Directory.Exists(destination) || File.GetAttributes(destination).HasFlag(FileAttributes.ReparsePoint))
                return CliResult.Fail("Choose an existing unlinked starter directory.");
            var restored = new List<string>();
            foreach (var (file, expected) in files)
            {
                var path = Path.Combine(destination, file);
                var folder = Path.GetDirectoryName(path)!;
                if (!Directory.Exists(folder) || File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint))
                    return CliResult.Fail("Restoring files requires existing unlinked project folders.");
                if (File.Exists(path)) continue;
                using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                using var writer = new StreamWriter(target);
                writer.Write(expected);
                restored.Add(file);
            }
            return CliResult.Success(restored.Count == 0 ? "No missing files." : string.Join(Environment.NewLine, restored));
        }
        if (check)
        {
            if (!Directory.Exists(destination) || File.GetAttributes(destination).HasFlag(FileAttributes.ReparsePoint))
                return CliResult.Fail("Choose an existing unlinked starter directory.");
            var changed = new List<string>();
            foreach (var (file, expected) in files)
            {
                var path = Path.Combine(destination, file);
                if (!File.Exists(path) || File.GetAttributes(Path.GetDirectoryName(path)!).HasFlag(FileAttributes.ReparsePoint)
                    || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)
                    || File.ReadAllText(path) != expected)
                    changed.Add(file);
            }
            return changed.Count == 0 ? CliResult.Success("Starter files match.") :
                CliResult.Fail("Missing or changed files: " + string.Join(", ", changed));
        }
        if (Directory.Exists(destination) || File.Exists(destination))
            return CliResult.Fail("Destination already exists. Choose a new name or directory.");

        var listing = string.Join(Environment.NewLine, files.Keys.Select(f => $"{name}/{f}"));
        if (!write) return CliResult.Success($"Preview only. Pass --write to create:{Environment.NewLine}{listing}");

        var stage = Directory.CreateDirectory(Path.Combine(parent.FullName, $".astraflow-{Guid.NewGuid():N}"));
        try
        {
            foreach (var (file, content) in files)
            {
                var path = Path.Combine(stage.FullName, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, content);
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
                    var name = SourceContracts.Name(contract.Type);
                    if (name is "AbstractValidator" or "IRequest" or "IRequestHandler" or "IStreamRequest" or "IStreamRequestHandler"
                        or "ICommand" or "IQuery" or "IStreamQuery" or "IFeature" or "IPipelineBehavior")
                        lines.Add($"{owner} implements {name}");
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

    internal static IEnumerable<string> Sources(string root)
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

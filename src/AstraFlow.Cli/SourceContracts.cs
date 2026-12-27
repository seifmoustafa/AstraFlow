using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AstraFlow.Cli;

internal static class SourceContracts
{
    internal static string? Name(TypeSyntax type) => Simple(type)?.Identifier.ValueText;

    private static SimpleNameSyntax? Simple(TypeSyntax type) => type switch
    {
        SimpleNameSyntax name => name,
        QualifiedNameSyntax qualified => qualified.Right,
        AliasQualifiedNameSyntax alias => alias.Name,
        _ => null
    };

    internal static CliResult Report(string command, string[] args)
    {
        const string usage = "astraflow doctor [directory]\nastraflow explain RequestName [directory]";
        if (args is ["--help" or "-h"]) return CliResult.Success(usage);
        var explain = command == "explain";
        var offset = explain ? 1 : 0;
        if (args.Length < offset || args.Length > offset + 1 || args.Any(a => a.StartsWith('-') || string.IsNullOrWhiteSpace(a)))
            return CliResult.Fail(usage);
        var root = args.Length == offset ? "." : args[offset];
        if (!Directory.Exists(root)) return CliResult.Fail("Choose an existing source directory.");
        var types = FeatureCommand.Sources(root).Order(StringComparer.Ordinal)
            .SelectMany(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path)).GetRoot()
                .DescendantNodes().OfType<TypeDeclarationSyntax>()).ToArray();
        var contracts = new HashSet<string>(StringComparer.Ordinal) { "IRequest", "IStreamRequest" };
        bool added;
        do
        {
            added = false;
            foreach (var type in types.OfType<InterfaceDeclarationSyntax>())
                if (type.BaseList?.Types.Any(b => Name(b.Type) is { } name && contracts.Contains(name)) == true)
                    added |= contracts.Add(type.Identifier.ValueText);
        } while (added);

        var requests = new List<string>();
        var links = new List<(string Request, string Role, string Owner)>();
        foreach (var type in types)
        {
            if (type is InterfaceDeclarationSyntax || type.Modifiers.Any(t => t.IsKind(SyntaxKind.AbstractKeyword))) continue;
            var owner = type.Identifier.ValueText;
            foreach (var item in type.BaseList?.Types ?? default)
            {
                if (Name(item.Type) is { } contract && contracts.Contains(contract))
                    requests.Add(owner);
                if (Simple(item.Type) is not GenericNameSyntax generic) continue;
                var role = generic.Identifier.ValueText switch
                {
                    "IRequestHandler" or "IStreamRequestHandler" => "handler",
                    "IPipelineBehavior" or "IStreamPipelineBehavior" => "behavior",
                    "AbstractValidator" or "IValidator" => "validator",
                    _ => null
                };
                if (role != null && Name(generic.TypeArgumentList.Arguments[0]) is { } request)
                    links.Add((request, role, owner));
            }
        }

        var report = new List<string> { "Partial source inventory by simple name. Confirm runtime registrations, policies and order separately." };
        var names = requests.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Where(name => !explain || name == args[0]).ToArray();
        if (explain && names.Length == 0) return CliResult.Fail("No matching request declaration in this source tree.");
        var findings = 0;
        foreach (var name in names)
        {
            var candidates = links.Where(l => l.Request == name).ToArray();
            var count = candidates.Count(l => l.Role == "handler");
            report.Add($"{name} | handler candidates: {count}");
            if (count != 1 || requests.Count(r => r == name) != 1)
            {
                findings++;
                report.Add(count == 0 ? "  Review missing handler or external registration." : "  Review ambiguous names or registrations.");
            }
            if (explain)
                foreach (var link in candidates.OrderBy(l => l.Role, StringComparer.Ordinal))
                    report.Add($"  {link.Role}: {link.Owner}");
        }
        report.Add($"{names.Length} request names, {findings} requiring review.");
        return CliResult.Success(string.Join(Environment.NewLine, report));
    }
}

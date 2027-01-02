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
        var types = new List<TypeDeclarationSyntax>();
        var registrations = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var path in FeatureCommand.Sources(root).Order(StringComparer.Ordinal))
        {
            var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(path)).GetRoot();
            types.AddRange(tree.DescendantNodes().OfType<TypeDeclarationSyntax>());
            foreach (var call in tree.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var method = call.Expression is MemberAccessExpressionSyntax access ? access.Name : call.Expression;
                if (method is GenericNameSyntax { Identifier.ValueText: "AddAstraFlowFeature", Arity: 3 } registration
                    && Name(registration.TypeArgumentList.Arguments[0]) is { } feature)
                    registrations[feature] = registrations.GetValueOrDefault(feature) + 1;
            }
        }
        var contracts = new HashSet<string>(StringComparer.Ordinal) { "IRequest", "IStreamRequest" };
        var handlerContracts = new HashSet<string>(StringComparer.Ordinal) { "IRequestHandler", "IStreamRequestHandler" };
        bool added;
        do
        {
            added = false;
            foreach (var type in types.OfType<InterfaceDeclarationSyntax>())
            {
                foreach (var parent in type.BaseList?.Types ?? default)
                {
                    if (Name(parent.Type) is not { } name) continue;
                    if (contracts.Contains(name)) added |= contracts.Add(type.Identifier.ValueText);
                    if (IsHandlerContract(name)) added |= handlerContracts.Add(type.Identifier.ValueText);
                }
            }
        } while (added);

        bool IsHandlerContract(string name) =>
            handlerContracts.Contains(name) || name.EndsWith("Handler", StringComparison.Ordinal);

        var interfaces = types.OfType<InterfaceDeclarationSyntax>()
            .ToLookup(type => (type.Identifier.ValueText, type.Arity));
        var unresolved = new HashSet<string>(StringComparer.Ordinal);
        var requests = new List<string>();
        var features = new List<string>();
        var links = new List<(string Request, string Role, string Owner)>();
        foreach (var type in types)
        {
            if (type is InterfaceDeclarationSyntax || type.Modifiers.Any(t => t.IsKind(SyntaxKind.AbstractKeyword))) continue;
            var owner = type.Identifier.ValueText;
            var handled = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in type.BaseList?.Types ?? default)
            {
                if (Name(item.Type) is { } contract && contracts.Contains(contract))
                    requests.Add(owner);
                if (Name(item.Type) is { } candidate && IsHandlerContract(candidate))
                    FindHandledRequests(item.Type, interfaces, handled, unresolved);
                if (Simple(item.Type) is not GenericNameSyntax generic) continue;
                if (generic.Identifier.ValueText == "IFeature" && generic.Arity == 2)
                    features.Add(owner);
                var role = generic.Identifier.ValueText switch
                {
                    "IPipelineBehavior" or "IStreamPipelineBehavior" => "behavior",
                    "AbstractValidator" or "IValidator" => "validator",
                    _ => null
                };
                if (role != null && Name(generic.TypeArgumentList.Arguments[0]) is { } request)
                    links.Add((request, role, owner));
            }
            foreach (var request in handled)
                links.Add((request, "handler", owner));
        }

        var report = new List<string> { "Partial source inventory by simple name. Confirm runtime registrations, policies and order separately." };
        var names = requests.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Where(name => !explain || name == args[0]).ToArray();
        var operations = features.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Where(name => !explain || name == args[0]).ToArray();
        if (explain && names.Length == 0 && operations.Length == 0)
            return CliResult.Fail("No matching request or feature declaration in this source tree.");
        var findings = 0;
        foreach (var name in names)
        {
            var candidates = links.Where(l => l.Request == name).ToArray();
            var count = candidates.Count(l => l.Role == "handler");
            report.Add($"{name} | handler candidates: {count}");
            if (count != 1 || requests.Count(r => r == name) != 1 || unresolved.Contains(name))
            {
                findings++;
                if (unresolved.Contains(name))
                    report.Add("  Review unresolved handler alias. Scan the common source root and check for ambiguous interface names.");
                else
                    report.Add(count == 0 ? "  Review missing handler or external registration." : "  Review ambiguous names or registrations.");
            }
            if (explain)
                foreach (var link in candidates.OrderBy(l => l.Role, StringComparer.Ordinal))
                    report.Add($"  {link.Role}: {link.Owner}");
        }
        foreach (var operation in operations)
        {
            var count = registrations.GetValueOrDefault(operation);
            report.Add($"{operation} | feature registration candidates: {count}");
            if (count == 1 && features.Count(name => name == operation) == 1) continue;
            findings++;
            report.Add(count == 0 ? "  Confirm registration in the host if this operation is enabled."
                : "  Review ambiguous feature names or registrations.");
        }
        var featureSummary = operations.Length == 0 ? "" : $", {operations.Length} feature names";
        report.Add($"{names.Length} request names{featureSummary}, {findings} requiring review.");
        return CliResult.Success(string.Join(Environment.NewLine, report));
    }

    private static void FindHandledRequests(TypeSyntax contract,
        ILookup<(string Name, int Arity), InterfaceDeclarationSyntax> interfaces,
        HashSet<string> handled, HashSet<string> unresolved)
    {
        // Carry the actual arguments across each inheritance edge. An alias can
        // reorder parameters, bind a concrete request, or inherit multiple handlers.
        var pending = new Stack<(TypeSyntax Type, Dictionary<string, string?>? Bindings)>();
        var visited = new HashSet<(string Name, int Arity, string Arguments)>();
        pending.Push((contract, null));
        while (pending.TryPop(out var current))
        {
            if (Simple(current.Type) is not { } simple) continue;
            var name = simple.Identifier.ValueText;
            var arguments = simple is GenericNameSyntax generic
                ? generic.TypeArgumentList.Arguments.Select(Resolve).ToArray()
                : Array.Empty<string?>();
            if ((name, arguments.Length) is ("IRequestHandler", 1 or 2) or ("IStreamRequestHandler", 2))
            {
                if (arguments[0] is { } request) handled.Add(request);
                continue;
            }

            var definitions = interfaces[(name, arguments.Length)].Take(2).ToArray();
            if (definitions.Length != 1)
            {
                if (definitions.Length > 1 || name.EndsWith("Handler", StringComparison.Ordinal) && name != "INotificationHandler")
                    foreach (var argument in arguments)
                        if (argument != null) unresolved.Add(argument);
                continue;
            }
            var definition = definitions[0];
            if (definition.BaseList == null || !visited.Add((name, arguments.Length, string.Join(",", arguments)))) continue;
            var bindings = new Dictionary<string, string?>(StringComparer.Ordinal);
            for (var i = 0; i < arguments.Length; i++)
                bindings[definition.TypeParameterList!.Parameters[i].Identifier.ValueText] = arguments[i];
            foreach (var parent in definition.BaseList.Types)
                pending.Push((parent.Type, bindings));

            string? Resolve(TypeSyntax argument) =>
                argument is IdentifierNameSyntax id && current.Bindings != null
                    && current.Bindings.TryGetValue(id.Identifier.ValueText, out var value)
                    ? value : Name(argument);
        }
    }
}

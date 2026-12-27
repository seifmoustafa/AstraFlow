using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AstraFlow.Cli;

// Syntax candidates only. Neither service resolution nor executing project code is needed.
internal static class StreamInspection
{
    public static IEnumerable<CliItem> FindAll(string[] files, string target, bool includeDetail)
    {
        var trees = files.Order(StringComparer.Ordinal)
            .Select(path => (path, root: CSharpSyntaxTree.ParseText(File.ReadAllText(path)).GetCompilationUnitRoot()))
            .ToArray();
        var aliases = new HashSet<string>(StringComparer.Ordinal) { "IStreamRequest" };
        var interfaces = trees.SelectMany(tree => tree.root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            .Where(type => type.Arity == 1).ToArray();
        bool changed;
        do
        {
            changed = false;
            foreach (var type in interfaces)
                if (type.BaseList?.Types.Any(item => StreamContract(item.Type) is { Arity: 1 } parent &&
                    aliases.Contains(parent.Identifier.ValueText)) == true)
                    changed |= aliases.Add(type.Identifier.ValueText);
        } while (changed);

        foreach (var (path, root) in trees)
            foreach (var item in Find(path, root, aliases, target, includeDetail))
                yield return item;
    }

    private static GenericNameSyntax? StreamContract(TypeSyntax type) => type switch
    {
        GenericNameSyntax simple => simple,
        QualifiedNameSyntax { Right: GenericNameSyntax name } qualified
            when qualified.Left.WithoutTrivia().ToString() is "AstraFlow.Mediator" or "global::AstraFlow.Mediator" => name,
        _ => null
    };

    private static IEnumerable<CliItem> Find(string file, CompilationUnitSyntax root, HashSet<string> aliases, string target, bool includeDetail)
    {
        var relative = file == target ? Path.GetFileName(file) : Path.GetRelativePath(target, file).Replace('\\', '/');
        foreach (var node in root.DescendantNodes())
        {
            if (node is BaseTypeSyntax { Parent.Parent: TypeDeclarationSyntax declaration } baseType)
            {
                var contract = StreamContract(baseType.Type);
                if (contract is null || contract.ContainsDiagnostics)
                    continue;

                var kind = (contract.Identifier.ValueText, contract.Arity) switch
                {
                    ("IStreamRequest", 1) => "stream-request",
                    (var alias, 1) when aliases.Contains(alias) => "stream-request",
                    ("IStreamRequestHandler", 2) => "stream-handler",
                    ("IStreamPipelineBehavior", 2) => "stream-behavior",
                    _ => null
                };
                if (kind is null)
                    continue;

                // Never copy a source line, a record constructor, comments or attributes to the report.
                var signature = contract.ReplaceTrivia(contract.DescendantTrivia(), (_, _) => default)
                    .NormalizeWhitespace().ToString();
                yield return Item(contract, kind, $"{declaration.Identifier.ValueText} : {signature}");
            }
            else if (node is InvocationExpressionSyntax invocation)
            {
                var name = invocation.Expression switch
                {
                    MemberAccessExpressionSyntax access => access.Name,
                    MemberBindingExpressionSyntax binding => binding.Name,
                    IdentifierNameSyntax identifier => identifier,
                    _ => null
                };
                if (name is null)
                    continue;

                var kind = name.Identifier.ValueText switch
                {
                    "AddAstraFlowStreamTelemetry" => "stream-telemetry",
                    "AddAstraFlowStreamValidation" => "stream-validation",
                    _ => null
                };
                if (kind is not null)
                    yield return Item(name, kind, name.Identifier.ValueText);
            }
        }

        CliItem Item(SyntaxNode node, string kind, string detail)
        {
            var location = node.GetLocation().GetLineSpan().StartLinePosition;
            // Report diffs compare IDs only. Detect signature changes even without --detail.
            var signature = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(detail)).AsSpan(0, 16));
            var id = $"{relative}:{location.Line + 1}:{location.Character + 1}:{kind}:{signature}";
            return new CliItem(id, kind, file, includeDetail ? detail : null);
        }
    }
}

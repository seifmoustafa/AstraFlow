using System.Reflection;
using AstraFlow.Generators;
using AstraFlow.Mapper;
using AstraFlow.Assertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace AstraFlow.Generators.Tests;

public sealed class ExecutableMapperGeneratorTests
{
    private const string DefaultInput = "public class Input { public int Count { get; set; } public string Name { get; set; } = \"\"; }";
    private const string DefaultOutput = "public class Output { public int Count { get; set; } public string Name { get; set; } = \"\"; }";

    private const string Declaration = """
using AstraFlow.Mapper;
namespace Example;
public class Input { public int Count { get; set; } public string Name { get; set; } = ""; }
public class Output { public int Count { get; set; } public string Name { get; set; } = ""; }
public static partial class Maps { [AstraGenerateMapping] public static partial Output Convert(Input source); }
""";

    [Fact]
    public void Negative_fixture_substitution_is_independent_of_windows_line_endings()
    {
        var windowsDeclaration = Declaration.Replace("\n", "\r\n", StringComparison.Ordinal);
        var source = ReplaceDeclaration(windowsDeclaration, DefaultOutput, "public class Output { public long Count { get; set; } public string Name { get; set; } = \"\"; }");

        source.Should().Contain("public class Output { public long Count");
        var (_, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.GetMessage().Contains("identical"));
    }

    [Fact]
    public void Generated_method_compiles_and_executes_and_guards_null()
    {
        var (compilation, result) = Generate(Declaration);
        result.Diagnostics.Should().BeEmpty();
        compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.Should().BeTrue();
        var assembly = Assembly.Load(stream.ToArray());
        var input = Activator.CreateInstance(assembly.GetType("Example.Input")!)!;
        input.GetType().GetProperty("Count")!.SetValue(input, 42);
        input.GetType().GetProperty("Name")!.SetValue(input, "Ada");
        var method = assembly.GetType("Example.Maps")!.GetMethod("Convert")!;
        var output = method.Invoke(null, [input])!;
        output.GetType().GetProperty("Count")!.GetValue(output).Should().Be(42);
        output.GetType().GetProperty("Name")!.GetValue(output).Should().Be("Ada");
        var error = Assert.Throws<TargetInvocationException>(() => method.Invoke(null, [null]));
        error.InnerException.Should().BeOfType<ArgumentNullException>();
    }

    [Fact]
    public void Generated_method_projects_collections_of_matching_scalar_models()
    {
        var source = """
using AstraFlow.Mapper;
public class InputItem { public string Name { get; set; } = ""; }
public class OutputItem { public string Name { get; set; } = ""; }
public class Input { public System.Collections.Generic.IEnumerable<InputItem> Items { get; set; } = System.Array.Empty<InputItem>(); }
public class Output { public System.Collections.Generic.IReadOnlyList<OutputItem> Items { get; set; } = System.Array.Empty<OutputItem>(); }
public static partial class Maps { [AstraGenerateMapping] public static partial Output Convert(Input source); }
""";

        var (compilation, result) = Generate(source);

        AssertNoGeneratorDiagnostics(result);
        AssertNoCompilationErrors(compilation);
        result.Results.Single().GeneratedSources.Single().SourceText.ToString().Should().Contain("Enumerable.Select(source.Items, item => new global::OutputItem");
        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.Should().BeTrue();
        var assembly = Assembly.Load(stream.ToArray());
        var inputType = assembly.GetType("Input")!;
        var itemType = assembly.GetType("InputItem")!;
        var input = Activator.CreateInstance(inputType)!;
        var item = Activator.CreateInstance(itemType)!;
        itemType.GetProperty("Name")!.SetValue(item, "Court 1");
        var inputItems = Array.CreateInstance(itemType, 1);
        inputItems.SetValue(item, 0);
        inputType.GetProperty("Items")!.SetValue(input, inputItems);
        var mapped = assembly.GetType("Maps")!.GetMethod("Convert")!.Invoke(null, [input])!;
        var outputItems = (System.Collections.IEnumerable)mapped.GetType().GetProperty("Items")!.GetValue(mapped)!;
        var outputItem = outputItems.Cast<object>().Single();
        outputItem.GetType().GetProperty("Name")!.GetValue(outputItem).Should().Be("Court 1");
    }

    [Fact]
    public void Generated_method_maps_inherited_auditable_properties_to_positional_record()
    {
        var source = """
using AstraFlow.Mapper;
public abstract class AuditableEntity<TKey>
{
    public TKey Id { get; set; } = default!;
    public System.DateTime CreatedAt { get; set; }
}
public sealed class WorkItem : AuditableEntity<System.Guid>
{
    public string Title { get; set; } = "";
    public System.DateTime? DueAt { get; set; }
}
public sealed record WorkItemResponse(System.Guid Id, string Title, System.DateTime CreatedAt, System.DateTime? DueAt);
public static partial class WorkItemMaps
{
    [AstraGenerateMapping]
    public static partial WorkItemResponse ToResponse(WorkItem source);
}
""";

        var (compilation, result) = Generate(source);

        result.Diagnostics.Should().BeEmpty();
        AssertNoCompilationErrors(compilation);
        result.Results.Single().GeneratedSources.Single().SourceText.ToString()
            .Should().Contain("new global::WorkItemResponse(")
            .And.Contain("source.Id")
            .And.Contain("source.CreatedAt");
        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.Should().BeTrue();
        var assembly = Assembly.Load(stream.ToArray());
        var item = Activator.CreateInstance(assembly.GetType("WorkItem")!)!;
        var id = Guid.NewGuid();
        var createdAt = new DateTime(2026, 11, 10, 8, 30, 0, DateTimeKind.Utc);
        var dueAt = createdAt.AddDays(3);
        item.GetType().GetProperty("Id")!.SetValue(item, id);
        item.GetType().GetProperty("CreatedAt")!.SetValue(item, createdAt);
        item.GetType().GetProperty("Title")!.SetValue(item, "Review");
        item.GetType().GetProperty("DueAt")!.SetValue(item, dueAt);

        var response = assembly.GetType("WorkItemMaps")!.GetMethod("ToResponse")!.Invoke(null, [item])!;

        response.GetType().GetProperty("Id")!.GetValue(response).Should().Be(id);
        response.GetType().GetProperty("Title")!.GetValue(response).Should().Be("Review");
        response.GetType().GetProperty("CreatedAt")!.GetValue(response).Should().Be(createdAt);
        response.GetType().GetProperty("DueAt")!.GetValue(response).Should().Be(dueAt);
    }

    [Fact]
    public void Generated_method_maps_nullable_scalars_and_non_nullable_to_nullable_record_parameters()
    {
        var source = """
using AstraFlow.Mapper;
public sealed class Input
{
    public decimal? Amount { get; set; }
    public int? Count { get; set; }
    public System.Guid? PublicId { get; set; }
    public System.DateTime? DueAt { get; set; }
    public System.DateTimeOffset? CompletedAt { get; set; }
    public int RequiredCount { get; set; }
}
public sealed record Output(decimal? amount, int? count, System.Guid? publicId, System.DateTime? dueAt,
    System.DateTimeOffset? completedAt, int? requiredCount);
public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial Output Convert(Input source);
}
""";

        var (compilation, result) = Generate(source);

        AssertNoGeneratorDiagnostics(result);
        AssertNoCompilationErrors(compilation);
        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.Should().BeTrue();
        var assembly = Assembly.Load(stream.ToArray());
        var input = Activator.CreateInstance(assembly.GetType("Input")!)!;
        input.GetType().GetProperty("Amount")!.SetValue(input, 12.50m);
        input.GetType().GetProperty("Count")!.SetValue(input, null);
        input.GetType().GetProperty("PublicId")!.SetValue(input, Guid.Empty);
        input.GetType().GetProperty("DueAt")!.SetValue(input, null);
        var completedAt = new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero);
        input.GetType().GetProperty("CompletedAt")!.SetValue(input, completedAt);
        input.GetType().GetProperty("RequiredCount")!.SetValue(input, 4);

        var output = assembly.GetType("Maps")!.GetMethod("Convert")!.Invoke(null, [input])!;

        output.GetType().GetProperty("amount")!.GetValue(output).Should().Be(12.50m);
        output.GetType().GetProperty("count")!.GetValue(output).Should().BeNull();
        output.GetType().GetProperty("publicId")!.GetValue(output).Should().Be(Guid.Empty);
        output.GetType().GetProperty("dueAt")!.GetValue(output).Should().BeNull();
        output.GetType().GetProperty("completedAt")!.GetValue(output).Should().Be(completedAt);
        output.GetType().GetProperty("requiredCount")!.GetValue(output).Should().Be(4);
    }

    [Fact]
    public void Request_values_override_command_defaults_including_explicit_nulls()
    {
        const string source = """
using AstraFlow.Mapper;
public sealed record CreateRequest(int? Quantity, string Name, string? Notes);
public sealed record CreateCommand(string Name, string? Notes = "default", int? Quantity = 5);
public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial CreateCommand ToCommand(this CreateRequest request);
}
""";
        var (compilation, result) = Generate(source);
        AssertNoGeneratorDiagnostics(result);
        AssertNoCompilationErrors(compilation);
        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.Should().BeTrue();
        var assembly = Assembly.Load(stream.ToArray());
        var map = assembly.GetType("Maps")!.GetMethod("ToCommand")!;
        foreach (var (quantity, notes) in new (int?, string?)[] { (null, null), (3, "memo") })
        {
            var request = Activator.CreateInstance(assembly.GetType("CreateRequest")!, quantity, "item", notes);
            var command = map.Invoke(null, [request])!;
            command.GetType().GetProperty("Name")!.GetValue(command).Should().Be("item");
            command.GetType().GetProperty("Notes")!.GetValue(command).Should().Be(notes);
            command.GetType().GetProperty("Quantity")!.GetValue(command).Should().Be(quantity);
        }
    }

    [Theory]
    [InlineData("string? Notes", "string? Other = null")]
    [InlineData("string? Notes", "string Notes = \"default\"")]
    [InlineData("string? Notes", "[System.Diagnostics.CodeAnalysis.DisallowNull] string? Notes = \"default\"")]
    [InlineData("int? Quantity", "int Quantity = 1")]
    [InlineData("int Quantity", "long Quantity = 1")]
    [InlineData("string? ApiKey", "string? ApiKey = null")]
    [InlineData("string? Notes, string? notes", "string? Notes = null")]
    public void Optional_command_parameters_still_require_unique_safe_request_matches(string input, string output)
    {
        var (_, result) = Generate($$"""
using AstraFlow.Mapper;
public sealed record CreateRequest(string Name, {{input}});
public sealed record CreateCommand(string Name, {{output}});
public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial CreateCommand ToCommand(CreateRequest request);
}
""");
        result.Diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "AFM001");
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Optional_command_mapping_rejects_a_competing_overload()
    {
        var (_, result) = Generate("""
using AstraFlow.Mapper;
public sealed record CreateRequest(string Name, int Quantity);
public sealed record CreateCommand(string Name, int? Quantity = null)
{
    public CreateCommand(string name, int quantity) : this(name, (int?)quantity) { }
}
public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial CreateCommand ToCommand(CreateRequest request);
}
""");
        result.Diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "AFM001" &&
            diagnostic.GetMessage().Contains("competing overloads"));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Generated_method_maps_parameterless_init_only_record_properties()
    {
        var source = """
using AstraFlow.Mapper;
public sealed class Input { public int Count { get; set; } }
public sealed record Output { public int Count { get; init; } }
public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial Output Convert(Input source);
}
""";

        var (compilation, result) = Generate(source);

        result.Diagnostics.Should().BeEmpty();
        AssertNoCompilationErrors(compilation);
        result.Results.Single().GeneratedSources.Single().SourceText.ToString().Should().Contain("Count = source.Count");
    }

    [Fact]
    public void Generated_method_maps_parameterless_init_only_class_properties()
    {
        var source = """
using AstraFlow.Mapper;
public sealed class Input { public int Count { get; set; } }
public sealed class Output { public int Count { get; init; } }
public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial Output Convert(Input source);
}
""";

        var (compilation, result) = Generate(source);

        AssertNoGeneratorDiagnostics(result);
        AssertNoCompilationErrors(compilation);
        result.Results.Single().GeneratedSources.Single().SourceText.ToString().Should().Contain("Count = source.Count");
        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.Should().BeTrue();
    }

    [Fact]
    public void Generated_method_maps_primary_constructor_parameters_and_init_properties()
    {
        var source = """
using AstraFlow.Mapper;
public sealed class Input { public System.Guid Id { get; set; } public string Title { get; set; } = ""; }
public sealed class Output(System.Guid id)
{
    public System.Guid Id { get; } = id;
    public string Title { get; init; } = "";
}
public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial Output Convert(Input source);
}
""";

        var (compilation, result) = Generate(source);

        result.Diagnostics.Should().BeEmpty();
        compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        var generated = result.Results.Single().GeneratedSources.Single().SourceText.ToString();
        generated.Should().Contain("new global::Output(source.Id)").And.Contain("Title = source.Title");
    }

    [Fact]
    public void Nullable_value_source_cannot_map_to_non_nullable_destination()
    {
        var source = ReplaceInput("public class Input { public int? Count { get; set; } }");

        var (_, result) = Generate(source);

        result.Diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "AFM001" &&
            diagnostic.GetMessage().Contains("nullable value", StringComparison.OrdinalIgnoreCase));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Editing_an_inherited_property_invalidates_its_generated_mapping()
    {
        const string source = """
using AstraFlow.Mapper;
public class AuditBase<TKey> { public TKey Id { get; set; } = default!; }
public sealed class WorkItem : AuditBase<System.Guid> { public string Title { get; set; } = ""; }
public sealed record WorkItemResponse(System.Guid Id, string Title);
public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial WorkItemResponse ToResponse(WorkItem source);
}
""";
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        var tree = CSharpSyntaxTree.ParseText(source, options);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToList();
        references.Add(MetadataReference.CreateFromFile(typeof(AstraGenerateMappingAttribute).Assembly.Location));
        var compilation = CSharpCompilation.Create("InheritedMappingIncrementalTest", [tree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new AstraFlowExecutableMapperGenerator().AsSourceGenerator()], parseOptions: options);

        driver = driver.RunGenerators(compilation);
        driver.GetRunResult().Results.Single().GeneratedSources.Should().ContainSingle();

        var changed = CSharpSyntaxTree.ParseText(source.Replace("public TKey Id", "public string Id", StringComparison.Ordinal), options);
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, changed));

        driver.GetRunResult().Diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "AFM001");
        driver.GetRunResult().Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Hidden_inherited_source_properties_are_reported_as_ambiguous()
    {
        const string source = """
using AstraFlow.Mapper;
public class BaseInput { public int Id { get; set; } }
public sealed class Input : BaseInput { public new int Id { get; set; } }
public sealed class Output { public int Id { get; set; } }
public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial Output Convert(Input source);
}
""";

        var (_, result) = Generate(source);

        result.Diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "AFM001" &&
            diagnostic.GetMessage().Contains("multiple distinct", StringComparison.Ordinal));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Multiple_matching_parameterized_constructors_are_rejected()
    {
        const string source = """
using AstraFlow.Mapper;
public sealed class Input { public int Count { get; set; } }
public sealed class Output
{
    public Output(int count) { Count = count; }
    public Output(int? count) { Count = count ?? 0; }
    public int Count { get; }
}
public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial Output Convert(Input source);
}
""";

        var (_, result) = Generate(source);

        result.Diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "AFM001" &&
            diagnostic.GetMessage().Contains("multiple accessible constructors", StringComparison.Ordinal));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Generated_method_invokes_declared_value_converter()
    {
        var source = """
using AstraFlow.Mapper;
public class Input { public System.Guid PublicId { get; set; } }
public class Output { [AstraValueConverter(typeof(IdEncoder), nameof(IdEncoder.Encode))] public string PublicId { get; set; } = ""; }
public static class IdEncoder { public static string Encode(System.Guid value) => value.ToString("N"); }
public static partial class Maps { [AstraGenerateMapping] public static partial Output Convert(Input source); }
""";

        var (compilation, result) = Generate(source);

        result.Diagnostics.Should().BeEmpty();
        compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        result.Results.Single().GeneratedSources.Single().SourceText.ToString().Should().Contain("global::IdEncoder.Encode(source.PublicId)");
    }

    [Fact]
    public void Invalid_value_converter_reports_unsupported_mapping()
    {
        var source = """
using AstraFlow.Mapper;
public class Input { public System.Guid PublicId { get; set; } }
public class Output { [AstraValueConverter(typeof(IdEncoder), nameof(IdEncoder.Encode))] public string PublicId { get; set; } = ""; }
public static class IdEncoder { public static int Encode(System.Guid value) => 0; }
public static partial class Maps { [AstraGenerateMapping] public static partial Output Convert(Input source); }
""";

        var (_, result) = Generate(source);

        result.Diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "AFM001" && diagnostic.GetMessage().Contains("value converter"));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Generated_collection_mapping_dispatches_declared_polymorphic_subtypes()
    {
        var source = """
using AstraFlow.Mapper;
public abstract class Animal { public string Name { get; set; } = ""; }
public sealed class Dog : Animal { public int BarkCount { get; set; } }
public abstract class AnimalDto { public string Name { get; set; } = ""; }
public sealed class DogDto : AnimalDto { public int BarkCount { get; set; } }
public class Input { public System.Collections.Generic.IEnumerable<Animal> Animals { get; set; } = System.Array.Empty<Animal>(); }
public class Output
{
    [AstraDerivedMapping(typeof(Dog), typeof(DogDto))]
    public System.Collections.Generic.IReadOnlyList<AnimalDto> Animals { get; set; } = System.Array.Empty<AnimalDto>();
}
public static partial class Maps { [AstraGenerateMapping] public static partial Output Convert(Input source); }
""";

        var (compilation, result) = Generate(source);

        result.Diagnostics.Should().BeEmpty();
        compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        result.Results.Single().GeneratedSources.Single().SourceText.ToString().Should().Contain("item switch");
        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.Should().BeTrue();
        var assembly = Assembly.Load(stream.ToArray());
        var input = Activator.CreateInstance(assembly.GetType("Input")!)!;
        var dog = Activator.CreateInstance(assembly.GetType("Dog")!)!;
        dog.GetType().GetProperty("Name")!.SetValue(dog, "Rex");
        dog.GetType().GetProperty("BarkCount")!.SetValue(dog, 3);
        var animals = Array.CreateInstance(assembly.GetType("Animal")!, 1);
        animals.SetValue(dog, 0);
        input.GetType().GetProperty("Animals")!.SetValue(input, animals);
        var output = assembly.GetType("Maps")!.GetMethod("Convert")!.Invoke(null, [input])!;
        var resultAnimals = (System.Collections.IEnumerable)output.GetType().GetProperty("Animals")!.GetValue(output)!;
        var dogDto = resultAnimals.Cast<object>().Single();
        dogDto.GetType().Name.Should().Be("DogDto");
        dogDto.GetType().GetProperty("BarkCount")!.GetValue(dogDto).Should().Be(3);
    }

    [Theory]
    [InlineData("public string Password { get; set; } = \"\";", "sensitive")]
    [InlineData("public required string Name { get; set; }", "non-required")]
    [InlineData("public string Name { get; protected init; } = \"\";", "public settable")]
    [InlineData("public long Count { get; set; }", "identical")]
    [InlineData("public object Count { get; set; } = new();", "identical")]
    [InlineData("public int Missing { get; set; }", "same name")]
    public void Unsafe_shapes_report_located_errors_and_emit_no_mapping(string property, string message)
    {
        var source = ReplaceOutput("public class Output { " + property + " }");
        var (_, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.Location.IsInSource && d.GetMessage().Contains(message));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Theory]
    [InlineData("public long Count { get; set; }", "Count")]
    [InlineData("public int Missing { get; set; }", "Missing")]
    [InlineData("public string Password { get; set; } = \"\";", "Password")]
    [InlineData("public int Count;", "Count")]
    public void Member_errors_identify_the_destination_member_and_mapping(string property, string memberName)
    {
        var source = ReplaceOutput("public class Output { " + property + " }");
        var (_, result) = Generate(source);
        var diagnostic = result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001").Subject;
        diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan).Should().Be(memberName);
        diagnostic.AdditionalLocations.Should().ContainSingle();
        var declaration = diagnostic.AdditionalLocations.Single();
        declaration.SourceTree!.GetText().ToString(declaration.SourceSpan).Should().Be("Convert");
    }

    [Fact]
    public void Referenced_destination_member_error_falls_back_to_mapping_declaration()
    {
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToList();
        var models = CSharpCompilation.Create("ReferencedModels", [CSharpSyntaxTree.ParseText("public class Input { public int Value { get; set; } } public class Output { public long Value { get; set; } }", options)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        models.Emit(stream).Success.Should().BeTrue();
        references.Add(MetadataReference.CreateFromImage(stream.ToArray()));
        references.Add(MetadataReference.CreateFromFile(typeof(AstraGenerateMappingAttribute).Assembly.Location));
        var tree = CSharpSyntaxTree.ParseText("using AstraFlow.Mapper; public static partial class Maps { [AstraGenerateMapping] public static partial Output Convert(Input source); }", options);
        var compilation = CSharpCompilation.Create("Consumer", [tree], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new AstraFlowExecutableMapperGenerator().AsSourceGenerator()], parseOptions: options);
        var result = driver.RunGenerators(compilation).GetRunResult();
        var diagnostic = result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001").Subject;
        diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan).Should().Be("Convert");
        diagnostic.AdditionalLocations.Should().BeEmpty();
    }

    [Fact]
    public void Internal_destination_constructor_from_another_assembly_is_not_accessible()
    {
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToList();
        var models = CSharpCompilation.Create("ReferencedModels", [CSharpSyntaxTree.ParseText(
                "public class Input { public int Value { get; set; } } public class Output { internal Output() { } public int Value { get; set; } }", options)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        models.Emit(stream).Success.Should().BeTrue();
        references.Add(MetadataReference.CreateFromImage(stream.ToArray()));
        references.Add(MetadataReference.CreateFromFile(typeof(AstraGenerateMappingAttribute).Assembly.Location));
        var tree = CSharpSyntaxTree.ParseText("using AstraFlow.Mapper; public static partial class Maps { [AstraGenerateMapping] public static partial Output Convert(Input source); }", options);
        var compilation = CSharpCompilation.Create("Consumer", [tree], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new AstraFlowExecutableMapperGenerator().AsSourceGenerator()], parseOptions: options);

        var result = driver.RunGenerators(compilation).GetRunResult();

        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" &&
            d.GetMessage().Contains("accessible parameterless constructor", StringComparison.Ordinal));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Theory]
    [InlineData("public Output(int value) { }", "accessible parameterless constructor")]
    [InlineData("private Output() { }", "accessible parameterless constructor")]
    public void Unsupported_constructors_are_reported(string constructor, string message)
    {
        var source = Declaration.Replace("public class Output {", "public class Output { " + constructor);
        var (_, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.Location.IsInSource && d.GetMessage().Contains(message));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Internal_destination_constructor_is_accessible_to_generated_code_in_the_same_assembly()
    {
        var source = Declaration
            .Replace("public class Input", "internal class Input", StringComparison.Ordinal)
            .Replace("public class Output", "internal class Output", StringComparison.Ordinal)
            .Replace("public static partial class Maps", "internal static partial class Maps", StringComparison.Ordinal)
            .Replace("public static partial Output Convert", "internal static partial Output Convert", StringComparison.Ordinal);

        var (compilation, result) = Generate(source);
        result.Diagnostics.Should().BeEmpty();
        compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Theory]
    [InlineData("public static partial Output Convert<T>(Input source)", "one value parameter")]
    [InlineData("public static partial Output? Convert(Input source)", "source and destination must be non-nullable")]
    [InlineData("public static partial Output Convert(Input? source)", "source and destination must be non-nullable")]
    public void Unsupported_mapping_method_shapes_have_actionable_diagnostics(string signature, string message)
    {
        var source = Declaration.Replace("public static partial Output Convert(Input source)", signature, StringComparison.Ordinal);

        var (_, result) = Generate(source);

        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" &&
            d.Location.IsInSource && d.GetMessage().Contains(message, StringComparison.Ordinal));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Generic_source_mapping_shape_is_rejected()
    {
        var inputType = "public class Input<T> { public int Count { get; set; } public string Name { get; set; } = \"\"; }";
        var source = ReplaceInput(inputType)
            .Replace("Convert(Input source)", "Convert(Input<int> source)", StringComparison.Ordinal);

        var (_, result) = Generate(source);

        result.Diagnostics.Should().Contain(d => d.Id == "AFM001" && d.Location.IsInSource);
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Generic_destination_mapping_shape_is_rejected()
    {
        var outputType = "public class Output<T> { public int Count { get; set; } public string Name { get; set; } = \"\"; }";
        var source = ReplaceOutput(outputType)
            .Replace("Output Convert(Input source)", "Output<int> Convert(Input source)", StringComparison.Ordinal);

        var (_, result) = Generate(source);

        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.Location.IsInSource);
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Generic_mapping_container_is_rejected()
    {
        var source = Declaration.Replace("public static partial class Maps", "public static partial class Maps<T>", StringComparison.Ordinal);

        var (_, result) = Generate(source);

        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.Location.IsInSource);
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Nested_mapping_types_are_rejected()
    {
        var source = Declaration
            .Replace(DefaultInput, "public class Models { public class Input { public int Count { get; set; } public string Name { get; set; } = \"\"; } public class Output { public int Count { get; set; } public string Name { get; set; } = \"\"; } }", StringComparison.Ordinal)
            .Replace(DefaultOutput, string.Empty, StringComparison.Ordinal)
            .Replace("Output Convert(Input source)", "Models.Output Convert(Models.Input source)", StringComparison.Ordinal);

        var (_, result) = Generate(source);

        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.Location.IsInSource);
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Valid_overloads_for_different_type_pairs_compile()
    {
        var source = Declaration + """

public class SecondInput { public int Value { get; set; } }
public class SecondOutput { public int Value { get; set; } }
public static partial class Maps { [AstraGenerateMapping] public static partial SecondOutput Convert(SecondInput source); }
""";

        var (compilation, result) = Generate(source);

        result.Diagnostics.Should().BeEmpty();
        result.Results.Single().GeneratedSources.Should().HaveCount(2);
        compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void Incomplete_mapping_declaration_does_not_crash_the_generator()
    {
        var source = Declaration.Replace("Output Convert(Input source);", "Output Convert(Input source;", StringComparison.Ordinal);

        var (compilation, result) = Generate(source);

        result.Diagnostics.Should().NotContain(d => d.Id == "CS8785");
        compilation.GetDiagnostics().Should().Contain(d => d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("public int Count;", "fields")]
    [InlineData("public int this[int index] { get => 0; set { } }", "properties")]
    [InlineData("public int Count { get; private set; }", "public settable")]
    [InlineData("public System.Collections.Generic.List<int> Count { get; set; } = new();", "nested objects")]
    public void Unsupported_destination_members_are_reported(string property, string message)
    {
        var source = ReplaceOutput("public class Output { " + property + " }");
        var (_, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.GetMessage().Contains(message));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Sensitive_values_do_not_appear_in_generated_sources_or_diagnostics()
    {
        const string secret = "value-not-to-be-emitted-7b31";
        var source = ReplaceOutput("public class Output { public string Password { get; set; } = \"" + secret + "\"; }");
        var (_, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.GetMessage().Contains("sensitive"));
        result.Diagnostics.Select(d => d.ToString()).Should().NotContain(text => text.Contains(secret));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Identical_enum_properties_compile()
    {
        var source = Declaration.Replace("public class Input", "public enum Status { Active }\npublic class Input")
            .Replace("int Count", "Status Count");
        var (compilation, result) = Generate(source);
        result.Diagnostics.Should().BeEmpty();
        compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void Different_enum_types_are_rejected()
    {
        var source = Declaration.Replace("public class Input", "public enum Status { Active }\npublic enum OtherStatus { Active }\npublic class Input")
            .Replace("public class Input { public int Count", "public class Input { public Status Count")
            .Replace("public class Output { public int Count", "public class Output { public OtherStatus Count");
        var (_, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.Location.IsInSource);
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Cancellation_is_propagated_by_the_generator_driver()
    {
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToList();
        references.Add(MetadataReference.CreateFromFile(typeof(AstraGenerateMappingAttribute).Assembly.Location));
        var compilation = CSharpCompilation.Create("CancelledMapping", [CSharpSyntaxTree.ParseText(Declaration, options)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new AstraFlowExecutableMapperGenerator().AsSourceGenerator()], parseOptions: options);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => driver.RunGenerators(compilation, cancellation.Token));
    }

    [Fact]
    public void Keyword_namespace_type_method_parameter_and_member_compile()
    {
        const string source = """
using AstraFlow.Mapper;
namespace @namespace;
public class @class { public int @event { get; set; } }
public class @struct { public int @event { get; set; } }
public static partial class @return { [AstraGenerateMapping] public static partial @struct @new(@class @params); }
""";
        var (compilation, result) = Generate(source);
        result.Diagnostics.Should().BeEmpty();
        compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void Extension_method_declaration_never_emits_invalid_implementation()
    {
        var source = Declaration.Replace("Convert(Input source)", "Convert(this Input source)");
        var (compilation, result) = Generate(source);
        var generatedErrors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error && d.Location.SourceTree?.FilePath.EndsWith(".g.cs", StringComparison.Ordinal) == true);
        generatedErrors.Should().BeEmpty();
        if (result.Diagnostics.IsEmpty)
        {
            compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        }
        else
        {
            result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.Location.IsInSource);
            result.Results.Single().GeneratedSources.Should().BeEmpty();
        }
    }

    [Fact]
    public void File_local_mapping_class_reports_error_instead_of_emitting_an_inaccessible_partial()
    {
        var source = Declaration.Replace("public static partial class Maps", "file static partial class Maps");
        var (_, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.Location.IsInSource);
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Repeated_compilation_is_deterministic()
    {
        var first = Generate(Declaration).Result.Results.Single().GeneratedSources.Single();
        var second = Generate(Declaration).Result.Results.Single().GeneratedSources.Single();
        first.HintName.Should().Be(second.HintName);
        first.SourceText.ToString().Should().Be(second.SourceText.ToString());
        first.SourceText.ToString().Should().Contain("Count = source.Count").And.Contain("Name = source.Name");
    }

    [Fact]
    public void Generated_mapping_compiles_with_CSharp9()
    {
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp9);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToList();
        references.Add(MetadataReference.CreateFromFile(typeof(AstraGenerateMappingAttribute).Assembly.Location));
        var source = Declaration.Replace("namespace Example;", "namespace Example {") + "\n}";
        var compilation = CSharpCompilation.Create("CSharp9Mapping", [CSharpSyntaxTree.ParseText(source, options)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new AstraFlowExecutableMapperGenerator().AsSourceGenerator()], parseOptions: options);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);

        diagnostics.Should().BeEmpty();
        output.GetDiagnostics().Where(d => d.Severity is DiagnosticSeverity.Warning or DiagnosticSeverity.Error).Should().BeEmpty();
        using var stream = new MemoryStream();
        output.Emit(stream).Success.Should().BeTrue();
    }

    [Fact]
    public void Duplicate_pairs_are_rejected_without_emission()
    {
        var source = Declaration.Replace("public static partial Output Convert(Input source);", "public static partial Output Convert(Input source); [AstraGenerateMapping] public static partial Output Other(Input source);");
        var (_, result) = Generate(source);
        result.Diagnostics.Should().HaveCount(2).And.OnlyContain(d => d.Id == "AFM001" && d.GetMessage().Contains("only once"));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Duplicate_pairs_do_not_prevent_other_pairs_from_compiling()
    {
        const string source = """
using AstraFlow.Mapper;
public class Input { public int Value { get; set; } }
public class Output { public int Value { get; set; } }
public class OtherInput { public int Value { get; set; } }
public class OtherOutput { public int Value { get; set; } }
public static partial class Maps
{
    [AstraGenerateMapping] public static partial Output Map(Input source);
    [AstraGenerateMapping] public static partial Output Again(Input source);
    [AstraGenerateMapping] public static partial OtherOutput Map(OtherInput source);
}
""";
        var (compilation, result) = Generate(source);
        result.Diagnostics.Should().HaveCount(2).And.OnlyContain(d => d.Id == "AFM001" && d.GetMessage().Contains("only once"));
        var generated = result.Results.Single().GeneratedSources.Should().ContainSingle().Subject;
        generated.SourceText.ToString().Should().Contain("global::OtherOutput Map(global::OtherInput source)");
        compilation.GetDiagnostics().Should().NotContain(d => d.Id == "CS8785" || (d.Severity == DiagnosticSeverity.Error && d.Location.SourceTree != null && d.Location.SourceTree.FilePath.EndsWith(".g.cs", StringComparison.Ordinal)));
    }

    [Fact]
    public void Nullable_source_member_cannot_flow_to_nonnullable_destination()
    {
        var source = ReplaceInput("public class Input { public int Count { get; set; } public string? Name { get; set; } }");
        var (_, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.GetMessage().Contains("nullability"));
    }

    [Theory]
    [InlineData("[System.Diagnostics.CodeAnalysis.MaybeNull] public string Name { get; set; } = \"\";")]
    [InlineData("public string Name { [return: System.Diagnostics.CodeAnalysis.MaybeNull] get; set; } = \"\";")]
    public void MaybeNull_source_getter_cannot_flow_to_nonnullable_destination(string property)
    {
        var source = ReplaceInput("public class Input { public int Count { get; set; } " + property + " }");
        var (compilation, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.GetMessage().Contains("nullability"));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
        compilation.GetDiagnostics().Should().NotContain(d => d.Id == "CS8785");
    }

    [Fact]
    public void Nullable_source_cannot_flow_to_disallow_null_destination()
    {
        var source = ReplaceInput("public class Input { public int Count { get; set; } public string? Name { get; set; } = \"\"; }");
        source = ReplaceOutput(source, "public class Output { public int Count { get; set; } [System.Diagnostics.CodeAnalysis.DisallowNull] public string? Name { get; set; } = \"\"; }");
        var (_, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.GetMessage().Contains("nullability"));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void MaybeNull_source_can_flow_to_nullable_destination()
    {
        var source = ReplaceInput("public class Input { public int Count { get; set; } [System.Diagnostics.CodeAnalysis.MaybeNull] public string Name { get; set; } = \"\"; }");
        source = ReplaceOutput(source, "public class Output { public int Count { get; set; } public string? Name { get; set; } = \"\"; }");
        var (compilation, result) = Generate(source);
        result.Diagnostics.Should().BeEmpty();
        compilation.GetDiagnostics().Where(d => d.Severity is DiagnosticSeverity.Warning or DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void Nonnullable_source_can_flow_to_disallow_null_destination()
    {
        var source = Declaration.Replace("public class Output { public int Count { get; set; } public string Name", "public class Output { public int Count { get; set; } [System.Diagnostics.CodeAnalysis.DisallowNull] public string? Name");
        var (compilation, result) = Generate(source);
        result.Diagnostics.Should().BeEmpty();
        compilation.GetDiagnostics().Where(d => d.Severity is DiagnosticSeverity.Warning or DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void Nullable_source_can_map_to_nullable_destination()
    {
        var source = Declaration.Replace("public string Name", "public string? Name");
        var (compilation, result) = Generate(source);
        result.Diagnostics.Should().BeEmpty();
        compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Theory]
    [InlineData("ref Input source")]
    [InlineData("in Input source")]
    [InlineData("out Input source")]
    public void By_reference_parameters_are_rejected_without_generated_implementation(string parameter)
    {
        var source = Declaration.Replace("Input source", parameter);
        var (_, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.Location.IsInSource && d.GetMessage().Contains("one value parameter"));
        result.Diagnostics.Should().NotContain(d => d.Id == "CS8785");
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Theory]
    [InlineData("params Input[] source")]
    [InlineData("Input source = default")]
    [InlineData("scoped Input source")]
    public void Parameter_shapes_the_generator_cannot_reproduce_are_diagnosed(string parameter)
    {
        var source = Declaration.Replace("Input source", parameter);
        var (compilation, result) = Generate(source);

        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.Location.IsInSource && d.GetMessage().Contains("one value parameter"));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
        compilation.GetDiagnostics().Should().NotContain(d => d.Id == "CS8826" || d.Id == "CS8785");
    }

    [Fact]
    public void Nullable_value_members_are_explicitly_rejected()
    {
        var source = Declaration.Replace("public class Input { public int Count", "public class Input { public int? Count", StringComparison.Ordinal);
        var (_, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.Location.IsInSource && d.GetMessage().Contains("nullable value"));
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Nullable_disabled_consumer_compiles_without_generated_nullability_warnings()
    {
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToList();
        references.Add(MetadataReference.CreateFromFile(typeof(AstraGenerateMappingAttribute).Assembly.Location));
        var compilation = CSharpCompilation.Create("NullableDisabled", [CSharpSyntaxTree.ParseText(Declaration, options)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Disable));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new AstraFlowExecutableMapperGenerator().AsSourceGenerator()], parseOptions: options);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        diagnostics.Should().BeEmpty();
        output.GetDiagnostics().Where(d => d.Severity is DiagnosticSeverity.Warning or DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void Distinct_pairs_generate_independent_compilable_methods()
    {
        var source = Declaration + """

public class SecondInput { public int Value { get; set; } }
public class SecondOutput { public int Value { get; set; } }
public static partial class OtherMaps { [AstraGenerateMapping] public static partial SecondOutput Convert(SecondInput source); }
""";
        var (compilation, result) = Generate(source);
        result.Diagnostics.Should().BeEmpty();
        result.Results.Single().GeneratedSources.Should().HaveCount(2);
        compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void Invalid_mapping_does_not_prevent_a_valid_mapping_from_being_generated()
    {
        var source = Declaration + """

public class BadInput { public int Value { get; set; } }
public class BadOutput { public long Value { get; set; } }
public static partial class BadMaps { [AstraGenerateMapping] public static partial BadOutput Convert(BadInput source); }
""";
        var (compilation, result) = Generate(source);
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001" && d.GetMessage().Contains("identical"));
        var generated = result.Results.Single().GeneratedSources.Should().ContainSingle().Subject;
        generated.SourceText.ToString().Should().Contain("partial class Maps").And.Contain("Count = source.Count");
        compilation.GetDiagnostics().Should().NotContain(d => d.Id == "CS8785");
    }

    [Fact]
    public void Broken_types_do_not_crash_the_generator()
    {
        var source = Declaration.Replace("Output Convert(Input source)", "Missing Convert(Input source)");
        var (_, result) = Generate(source);
        result.Diagnostics.Should().Contain(d => d.Id == "AFM001");
        result.Diagnostics.Should().NotContain(d => d.Id == "CS8785");
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Editing_a_source_property_updates_diagnostics_on_the_same_driver()
    {
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        var tree = CSharpSyntaxTree.ParseText(Declaration, options);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToList();
        references.Add(MetadataReference.CreateFromFile(typeof(AstraGenerateMappingAttribute).Assembly.Location));
        var compilation = CSharpCompilation.Create("IncrementalTest", [tree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new AstraFlowExecutableMapperGenerator().AsSourceGenerator()], parseOptions: options);
        driver = driver.RunGenerators(compilation);
        driver.GetRunResult().Results.Single().GeneratedSources.Should().ContainSingle();
        var changed = CSharpSyntaxTree.ParseText(Declaration.Replace("public class Input { public int Count", "public class Input { public long Count"), options);
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, changed));
        driver.GetRunResult().Diagnostics.Should().Contain(d => d.Id == "AFM001");
        driver.GetRunResult().Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Editing_one_pair_preserves_the_other_generated_method()
    {
        const string second = """
using AstraFlow.Mapper;
namespace Other;
public class Source { public int Value { get; set; } }
public class Destination { public int Value { get; set; } }
public static partial class Maps { [AstraGenerateMapping] public static partial Destination Convert(Source source); }
""";
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12);
        var firstTree = CSharpSyntaxTree.ParseText(Declaration, options);
        var secondTree = CSharpSyntaxTree.ParseText(second, options);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToList();
        references.Add(MetadataReference.CreateFromFile(typeof(AstraGenerateMappingAttribute).Assembly.Location));
        var compilation = CSharpCompilation.Create("IncrementalPairs", [firstTree, secondTree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new AstraFlowExecutableMapperGenerator().AsSourceGenerator()], parseOptions: options,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
        driver = driver.RunGenerators(compilation);
        var before = driver.GetRunResult().Results.Single().GeneratedSources.Single(s => s.SourceText.ToString().Contains("namespace Other"));
        driver = driver.RunGenerators(compilation);
        var incrementalOutputs = driver.GetRunResult().Results.Single().TrackedOutputSteps.Values.SelectMany(steps => steps).SelectMany(step => step.Outputs).ToArray();
        incrementalOutputs.Count(output => output.Reason == IncrementalStepRunReason.Cached).Should().BeGreaterThanOrEqualTo(2);
        var changed = CSharpSyntaxTree.ParseText(Declaration.Replace("public class Input { public int Count", "public class Input { public long Count"), options);
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(firstTree, changed));
        var result = driver.GetRunResult();
        result.Diagnostics.Should().ContainSingle(d => d.Id == "AFM001");
        var after = result.Results.Single().GeneratedSources.Should().ContainSingle().Subject;
        after.HintName.Should().Be(before.HintName);
        after.SourceText.ToString().Should().Be(before.SourceText.ToString());
        var trackedOutputs = result.Results.Single().TrackedOutputSteps.Values.SelectMany(steps => steps).SelectMany(step => step.Outputs).ToArray();
        trackedOutputs.Should().ContainSingle(output => output.Reason == IncrementalStepRunReason.Modified);
    }

    [Fact]
    public void ConstructorConverter_PreservesConvertedValueOnMutableProperty()
    {
        var (compilation, result) = Generate("""
using AstraFlow.Mapper;
public record Input(string Name, int Count);
public class Output([AstraValueConverter(typeof(Maps), nameof(Maps.Normalize))] string name)
{
    public string Name { get; set; } = name;
    public int Count { get; set; }
}
public static partial class Maps
{
    public static string Normalize(string value) => value.Trim();
    [AstraGenerateMapping]
    public static partial Output Convert(Input input);
    public static string Test()
    {
        var output = Convert(new Input(" blue ", 42));
        return output.Name + "/" + output.Count;
    }
}
""");
        AssertNoGeneratorDiagnostics(result);
        AssertNoCompilationErrors(compilation);
        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.Should().BeTrue();
        var assembly = Assembly.Load(stream.ToArray());
        assembly.GetType("Maps")!.GetMethod("Test")!.Invoke(null, null)!.ToString().Should().Be("blue/42");
    }

    [Theory]
    [InlineData("file static class Hidden { public static int Convert(int value) => value; } public record Output([AstraValueConverter(typeof(Hidden), nameof(Hidden.Convert))] int Id);")]
    [InlineData("public class Output { private static class Hidden { public static int Convert(int value) => value; } public Output([AstraValueConverter(typeof(Hidden), nameof(Hidden.Convert))] int id) => Id = id; public int Id { get; } }")]
    [InlineData("public class Output { private static class Hidden { public static class Inner { public static int Convert(int value) => value; } } [AstraValueConverter(typeof(Hidden.Inner), nameof(Hidden.Inner.Convert))] public int Id { get; set; } }")]
    public void InaccessibleConverterType_ReportsUnsupportedMapping(string output)
    {
        var (_, result) = Generate($$"""
using AstraFlow.Mapper;
public record Input(int Id);
{{output}}
public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial Output Convert(Input request);
}
""");
        result.Diagnostics.Single().Id.Should().Be("AFM001");
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void MakingConverterFileLocal_InvalidatesPreviouslyGeneratedMapping()
    {
        const string source = """
using AstraFlow.Mapper;
internal static class Converter { public static int Convert(int value) => value; }
public record Input(int Id);
public record Output([AstraValueConverter(typeof(Converter), nameof(Converter.Convert))] int Id);
public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial Output Convert(Input request);
}
""";
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        var tree = CSharpSyntaxTree.ParseText(source, options);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToList();
        references.Add(MetadataReference.CreateFromFile(typeof(AstraGenerateMappingAttribute).Assembly.Location));
        var compilation = CSharpCompilation.Create("ConverterEdit", [tree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new AstraFlowExecutableMapperGenerator().AsSourceGenerator()], parseOptions: options);
        driver = driver.RunGenerators(compilation);
        driver.GetRunResult().Results.Single().GeneratedSources.Should().ContainSingle();
        var changed = CSharpSyntaxTree.ParseText(source.Replace("internal static", "file static"), options);
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, changed));
        driver.GetRunResult().Diagnostics.Single().Id.Should().Be("AFM001");
        driver.GetRunResult().Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void OptionalNestedMapping_ComposesGeneratedChildAndTypedIdsWithSingleReads()
    {
        const string source = """
#nullable enable
using AstraFlow.Mapper;
public sealed record AddressInput(string City, int? ZoneId);
public sealed record Address(string City,
    [AstraValueConverter(typeof(Maps), nameof(Maps.Id))] ZoneId? ZoneId);
public readonly record struct ZoneId(int Value);
public sealed class OrderInput(AddressInput? address)
{
    public int Reads { get; private set; }
    public AddressInput? Delivery { get { Reads++; return address; } }
    public AddressInput? Billing => null;
}
public sealed class Order
{
    [AstraValueConverter(typeof(Maps), nameof(Maps.MapAddress))]
    public Address? Delivery { get; init; }
    [AstraValueConverter(typeof(Maps), nameof(Maps.MapAddress))]
    public Address? Billing { get; init; }
}
public static partial class Maps
{
    private static int calls;
    public static ZoneId Id(int value) { calls++; return new(value); }
    [AstraGenerateMapping] public static partial Address MapAddress(AddressInput source);
    [AstraGenerateMapping] public static partial Order MapOrder(OrderInput __astraValue);
    public static string Test()
    {
        var input = new OrderInput(new AddressInput("Cairo", 42));
        var order = MapOrder(input);
        var other = MapOrder(new OrderInput(new AddressInput("Oslo", null)));
        return $"{order.Delivery!.City}/{order.Delivery.ZoneId!.Value.Value}/{input.Reads}/{calls}/{order.Billing is null}/{other.Delivery!.ZoneId is null}";
    }
}
""";
        var (compilation, result) = Generate(source);
        AssertNoGeneratorDiagnostics(result);
        AssertNoCompilationErrors(compilation);
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Warning);
        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.Should().BeTrue();
        var assembly = Assembly.Load(stream.ToArray());
        Assert.Equal("Cairo/42/1/1/True/True", assembly.GetType("Maps")!.GetMethod("Test")!.Invoke(null, null));
    }

    [Fact]
    public void OptionalNestedMapping_RefreshesOnConverterSignatureEdit()
    {
        const string source = """
using AstraFlow.Mapper;
public sealed record ChildInput(int Id);
public sealed record Child(int Id);
public sealed record Input(ChildInput? Delivery);
public sealed record Output([AstraValueConverter(typeof(Maps), nameof(Maps.Convert))] Child? Delivery);
public static partial class Maps
{
    public static Child Convert(ChildInput value) => new(value.Id);
    [AstraGenerateMapping] public static partial Output Map(Input source);
}
""";
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        var tree = CSharpSyntaxTree.ParseText(source, options);
        var compilation = Generate(source).Compilation.RemoveAllSyntaxTrees().AddSyntaxTrees(tree);
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new AstraFlowExecutableMapperGenerator().AsSourceGenerator()], parseOptions: options);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        AssertNoCompilationErrors(output);
        var result = driver.GetRunResult();
        AssertNoGeneratorDiagnostics(result);
        var generated = result.Results.Single().GeneratedSources.Single().SourceText.ToString();
        Assert.Contains("switch", generated);
        var changed = CSharpSyntaxTree.ParseText(source.Replace("ChildInput value", "object value")
            .Replace("new(value.Id)", "new(0)"), options);
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, changed));
        driver.GetRunResult().Diagnostics.Single().Id.Should().Be("AFM001");
        driver.GetRunResult().Results.Single().GeneratedSources.Should().BeEmpty();
        driver = driver.RunGenerators(compilation);
        Assert.Equal(generated, driver.GetRunResult().Results.Single().GeneratedSources.Single().SourceText.ToString());
    }

    [Fact]
    public void ExactNullableConverterRetainsItsOwnNullHandling()
    {
        var (compilation, result) = Generate("""
using AstraFlow.Mapper;
public readonly record struct ZoneId(int Value);
public sealed record Input(int? ZoneId);
public sealed record Output([AstraValueConverter(typeof(Maps), nameof(Maps.Id))] ZoneId? ZoneId);
public static partial class Maps
{
    public static ZoneId Id(int value) => new(value);
    public static ZoneId? Id(int? value) => new ZoneId(value ?? -1);
    [AstraGenerateMapping] public static partial Output Map(Input source);
    public static int Test() => Map(new Input(null)).ZoneId!.Value.Value;
}
""");
        AssertNoGeneratorDiagnostics(result);
        AssertNoCompilationErrors(compilation);
        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.Should().BeTrue();
        Assert.Equal(-1, Assembly.Load(stream.ToArray()).GetType("Maps")!.GetMethod("Test")!.Invoke(null, null));
    }

    [Theory]
    [InlineData("public Child Delivery { get; init; } = null!;")]
    [InlineData("[System.Diagnostics.CodeAnalysis.DisallowNull] public Child? Delivery { get; init; }")]
    [InlineData("public Child? Password { get; init; }")]
    public void OptionalNestedMapping_RejectsSensitiveAndNonNullableDestinations(string member)
    {
        var (_, result) = Generate($$"""
using AstraFlow.Mapper;
public sealed record ChildInput(string City);
public sealed record Child(string City);
public sealed record Input(ChildInput? Delivery, ChildInput? Password);
public sealed class Output
{
    [AstraValueConverter(typeof(Maps), nameof(Maps.MapChild))]
    {{member}}
}
public static partial class Maps
{
    public static Child MapChild(ChildInput source) => new(source.City);
    [AstraGenerateMapping] public static partial Output Map(Input source);
}
""");
        result.Diagnostics.Single().Id.Should().Be("AFM001");
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void ConstructorOnly_PreservesHostValuesAndConvertsTypedId()
    {
        const string source = """
#nullable enable
using AstraFlow.Mapper;
public sealed record Input(int ProductId, string Name, string Role);
public readonly record struct ProductId(int Value);
public sealed record Command(
    [AstraValueConverter(typeof(Maps), nameof(Maps.ToId))] ProductId ProductId,
    string Name)
{
    public string Role { get; init; } = "host";
    public bool Enabled => true;
}
public static partial class Maps
{
    public static ProductId ToId(int value) => new(value);
    [AstraGenerateMapping(ConstructorOnly = true)]
    public static partial Command Convert(Input request);
    public static string Test() {
        var output = Convert(new Input(42, "blue", "admin"));
        return output.ProductId.Value + "/" + output.Name + "/" + output.Role;
    }
}
""";
        var (compilation, result) = Generate(source);
        AssertNoGeneratorDiagnostics(result);
        AssertNoCompilationErrors(compilation);
        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.Should().BeTrue();
        var assembly = Assembly.Load(stream.ToArray());
        var output = assembly.GetType("Maps")!.GetMethod("Test")!.Invoke(null, null);
        output!.ToString().Should().Be("42/blue/host");

        Generate(source.Replace("(ConstructorOnly = true)", "")).Result.Diagnostics
            .Single().Id.Should().Be("AFM001");
    }

    [Theory]
    [InlineData("public record Output(int Password);")]
    [InlineData("public record Output(int Id) { public required string Extra { get; init; } }")]
    [InlineData("public record Output(int Id) { public Output() : this(1) {} }")]
    [InlineData("public record Output([AstraValueConverter(typeof(Maps), \"Missing\")] int Id);")]
    [InlineData("public record Output { public int Id { get; init; } }")]
    public void ConstructorOnly_RejectsUnsupportedOrSensitiveInputs(string output)
    {
        var (_, result) = Generate($$"""
using AstraFlow.Mapper;
public record Input(int Id, int Password);
{{output}}
public static partial class Maps
{
    [AstraGenerateMapping(ConstructorOnly = true)]
    public static partial Output Convert(Input request);
}
""");
        result.Diagnostics.Single().Id.Should().Be("AFM001");
        result.Results.Single().GeneratedSources.Should().BeEmpty();
    }

    private static (Compilation Compilation, GeneratorDriverRunResult Result) Generate(string source)
    {
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToList();
        references.Add(MetadataReference.CreateFromFile(typeof(AstraGenerateMappingAttribute).Assembly.Location));
        var compilation = CSharpCompilation.Create("GeneratedMappingTest", [CSharpSyntaxTree.ParseText(source, options)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new AstraFlowExecutableMapperGenerator().AsSourceGenerator()], parseOptions: options);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        return (output, driver.GetRunResult());
    }

    private static void AssertNoCompilationErrors(Compilation compilation)
    {
        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors.Select(diagnostic => diagnostic.ToString())));
    }

    private static void AssertNoGeneratorDiagnostics(GeneratorDriverRunResult result)
    {
        Assert.True(result.Diagnostics.IsEmpty, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.ToString())));
    }

    private static string ReplaceInput(string inputDeclaration) => ReplaceInput(Declaration, inputDeclaration);

    private static string ReplaceInput(string source, string inputDeclaration) =>
        ReplaceDeclaration(source, DefaultInput, inputDeclaration);

    private static string ReplaceOutput(string outputDeclaration) => ReplaceOutput(Declaration, outputDeclaration);

    private static string ReplaceOutput(string source, string outputDeclaration) =>
        ReplaceDeclaration(source, DefaultOutput, outputDeclaration);

    private static string ReplaceDeclaration(string source, string original, string replacement)
    {
        if (!source.Contains(original, StringComparison.Ordinal))
            throw new InvalidOperationException("The generated mapping test fixture declaration was not found.");

        return source.Replace(original, replacement, StringComparison.Ordinal);
    }
}

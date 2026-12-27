namespace AstraFlow.Cli;

internal static class Starter
{
    internal static Dictionary<string, string> Render(string name, string preset)
    {
        var files = new Dictionary<string, string>();
        string Read(string template)
        {
            using var reader = new StreamReader(typeof(Starter).Assembly.GetManifestResourceStream("Starter." + template)
                ?? throw new InvalidOperationException("Missing starter resource."));
            return reader.ReadToEnd().Replace("__Feature__", name, StringComparison.Ordinal)
                .Replace("__Version__", typeof(Starter).Assembly.GetName().Version!.ToString(3), StringComparison.Ordinal)
                .ReplaceLineEndings("\n");
        }

        if (preset is "slice" or "crud")
        {
            files[name + ".cs"] = Read(preset == "slice" ? "Slice.cs" : "Crud.cs");
            return files;
        }

        if (preset is not ("minimal" or "mvc" or "worker" or "library"))
            throw new ArgumentException("Unknown starter preset. " + FeatureCommand.Usage);

        var project = Read("Api.csproj");
        if (preset is "worker" or "library")
        {
            project = project.Replace("Microsoft.NET.Sdk.Web", "Microsoft.NET.Sdk", StringComparison.Ordinal);
            if (preset == "worker")
            {
                project = project.Replace("<TargetFramework>", "<OutputType>Exe</OutputType>\n    <TargetFramework>", StringComparison.Ordinal)
                    .Replace("<ItemGroup>", "<ItemGroup>\n    <PackageReference Include=\"Microsoft.Extensions.Hosting\" Version=\"10.0.2\" />", StringComparison.Ordinal);
            }
        }
        files["Api/Api.csproj"] = project;
        if (preset != "library")
            files["Api/Program.cs"] = Read(preset switch
            {
                "mvc" => "Controller.cs",
                "worker" => "Worker.cs",
                _ => "Program.cs"
            });
        files["Api/Feature.cs"] = Read("Feature.cs");
        files["Tests/Tests.csproj"] = Read("Tests.csproj");
        files["Tests/FeatureTests.cs"] = Read("FeatureTests.cs");
        if (preset is "minimal" or "mvc")
        {
            files["Tests/Tests.csproj"] = files["Tests/Tests.csproj"].Replace("<ItemGroup>",
                $"<ItemGroup>\n    <PackageReference Include=\"AstraFlow.Testing.AspNetCore\" Version=\"{typeof(Starter).Assembly.GetName().Version!.ToString(3)}\" />",
                StringComparison.Ordinal);
            files["Tests/HttpTests.cs"] = Read("HttpTests.cs").Replace("__ConfigureHost__", preset == "mvc"
                ? $"app => app.MapControllers(), builder => {{ builder.Services.AddFeature(); builder.Services.AddControllers().AddApplicationPart(typeof({name}Controller).Assembly); }}"
                : "app => app.MapPost(\"/preview\", Preview.Handle), builder => builder.Services.AddFeature()", StringComparison.Ordinal);
        }
        return files;
    }
}

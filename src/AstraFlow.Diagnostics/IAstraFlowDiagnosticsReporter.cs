using System.Text.Json;

namespace AstraFlow.Diagnostics;

/// <summary>
/// Creates framework-neutral diagnostics reports for registered AstraFlow services.
/// </summary>
public interface IAstraFlowDiagnosticsReporter
{
    /// <summary>
    /// Creates a deterministic in-memory diagnostics report.
    /// </summary>
    /// <returns>The diagnostics report.</returns>
    AstraFlowDiagnosticReport CreateReport();

    /// <summary>
    /// Creates a versioned flow manifest from captured mediator and projection registration metadata and mapping-plan providers.
    /// </summary>
    /// <remarks>
    /// The manifest is a partial registration snapshot. It does not report AstraFlow registrations added after
    /// diagnostics registration, dynamic runtime behavior, or application execution paths. Projection registry
    /// details are limited to entries matching metadata captured at diagnostics registration.
    /// </remarks>
    /// <returns>The flow manifest.</returns>
    AstraFlowManifest CreateFlowManifest();

    /// <summary>
    /// Creates a JSON flow manifest.
    /// </summary>
    /// <param name="jsonOptions">Optional JSON serializer options.</param>
    /// <returns>Manifest JSON text.</returns>
    string CreateFlowManifestJson(JsonSerializerOptions? jsonOptions = null);

    /// <summary>
    /// Creates a JSON diagnostics report.
    /// </summary>
    /// <param name="jsonOptions">Optional JSON serializer options.</param>
    /// <returns>JSON report text.</returns>
    string CreateJsonReport(JsonSerializerOptions? jsonOptions = null);

    /// <summary>
    /// Creates a Markdown diagnostics report.
    /// </summary>
    /// <returns>Markdown report text.</returns>
    string CreateMarkdownReport();
}

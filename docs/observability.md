# Observability

`AstraFlow.OpenTelemetry` uses .NET `ActivitySource` and `Meter` without requiring an exporter in core packages. A sampled trace describes one observed execution. Missing spans cannot establish that a handler or access check never ran. Keep payloads and tenant identifiers out of custom tags.

**Available since 2.7.0** — Use `services.AddAstraFlowStreamTelemetry()` before `services.AddAstraFlowStreamValidation()` to include validation in each trace. You can use either integration independently. Register the mediator as usual.

Each first move starts an `astraflow.stream` activity when sampled. Completion or disposal records `astraflow.stream.duration` in milliseconds and `astraflow.stream.items` once. Duration includes consumer pauses. The outcome tag `astraflow.stream.outcome` distinguishes `completed`, `disposed` (early exit), `cancelled` (an observed cancellation exception) and `faulted`. Dispose manually acquired enumerators. Unused streams emit nothing.

The metrics contain only the outcome tag. Activities omit row values, request data and exception messages. The existing type-name option and redactor apply. Sampling suppresses activities independently of metrics. Set `AstraFlowTelemetryOptions.Enabled` to false to disable both.

## Install

```powershell
dotnet add package AstraFlow.OpenTelemetry --version 2.7.1
```

Register it after mediator registration:

```csharp
using AstraFlow.OpenTelemetry;

builder.Services.AddAstraFlowMediator(typeof(Program));
builder.Services.AddAstraFlowOpenTelemetry();
```

## Activity And Metric Names

Activity source:

- `AstraFlow`

Meter:

- `AstraFlow`

Activities:

- `astraflow.request`
- `astraflow.request.void`
- `astraflow.notification.publish`
- `astraflow.mapping.validate`
- `astraflow.projection.validate`

Metrics:

- `astraflow.request.duration`
- `astraflow.request.failures`
- `astraflow.notification.duration`
- `astraflow.notification.failures`
- `astraflow.validation.findings`

## Payload Safety

By default AstraFlow telemetry does not emit request payload values, DTO payload values, secrets, tokens, connection strings, or object contents.

`AstraFlowDefaultTelemetryRedactor` uses the shared `AstraFlow.Security` redaction policy. If a future or custom telemetry tag name looks sensitive, its value is replaced with `[redacted]`.

Type names are omitted by default to avoid high-cardinality tags:

```csharp
builder.Services.AddAstraFlowOpenTelemetry(options =>
{
    options.IncludeOperationTypeNames = false;
});
```

Opt in only when your telemetry backend and cardinality budget allow it:

```csharp
builder.Services.AddAstraFlowOpenTelemetry(options =>
{
    options.IncludeOperationTypeNames = true;
});
```

## Disable Switch

Disable AstraFlow telemetry at runtime configuration boundaries:

```csharp
builder.Services.AddAstraFlowOpenTelemetry(options =>
{
    options.Enabled = false;
});
```

When disabled, AstraFlow does not create activities and does not record metrics.

## Sampling

Use `ShouldTraceOperation` to skip selected activities while keeping metrics enabled:

```csharp
builder.Services.AddAstraFlowOpenTelemetry(options =>
{
    options.ShouldTraceOperation = name => name != AstraFlowTelemetryNames.NotificationActivity;
});
```

## OpenTelemetry Setup

Configure OpenTelemetry in the application and add AstraFlow's source and meter:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource(AstraFlowTelemetryNames.ActivitySourceName))
    .WithMetrics(metrics => metrics.AddMeter(AstraFlowTelemetryNames.MeterName));
```

The `AstraFlow.OpenTelemetry` package itself does not reference the OpenTelemetry SDK. Your app owns exporter choices, sampling policy, processors, and resource metadata.

## Validation Finding Metrics

Record validation finding counts without payloads:

```csharp
telemetry.RecordValidationFindings(findingCount);
```

This records only a count. It does not record invalid values or validation payloads.

## Mapping And Projection Validation

Wrap mapper and projection validation in telemetry activities:

```csharp
validator.ValidateWithAstraFlowTelemetry(mappingOptions, telemetry);
var report = projectionValidator.ValidateWithAstraFlowTelemetry(mappingOptions, telemetry);
```

The activities report success or error status. They do not attach mapping source values or DTO payloads.

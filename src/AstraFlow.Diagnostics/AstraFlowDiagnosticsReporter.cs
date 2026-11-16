using System.Reflection;
using System.Text;
using System.Text.Json;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AstraFlow.Diagnostics;

internal sealed class AstraFlowDiagnosticsReporter : IAstraFlowDiagnosticsReporter
{
    private readonly AstraFlowDiagnosticsSnapshot _snapshot;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AstraFlowDiagnosticsOptions _options;

    public AstraFlowDiagnosticsReporter(
        AstraFlowDiagnosticsSnapshot snapshot,
        IServiceScopeFactory scopeFactory,
        AstraFlowDiagnosticsOptions options)
    {
        _snapshot = snapshot;
        _scopeFactory = scopeFactory;
        _options = options;
    }

    /// <inheritdoc />
    public AstraFlowDiagnosticReport CreateReport()
    {
        var descriptors = _snapshot.Descriptors;
        var requestHandlers = GetRegistrations(
            descriptors,
            ("Request handler", typeof(IRequestHandler<,>)),
            ("Void request handler", typeof(IRequestHandler<>)),
            ("Stream request handler", typeof(IStreamRequestHandler<,>)));
        var notificationHandlers = GetRegistrations(descriptors, "Notification handler", typeof(INotificationHandler<>));
        var pipelineBehaviors = GetRegistrations(
            descriptors,
            ("Pipeline behavior", typeof(IPipelineBehavior<,>)),
            ("Void pipeline behavior", typeof(IRequestPipelineBehavior<>)),
            ("Stream pipeline behavior", typeof(IStreamPipelineBehavior<,>)),
            ("Request pre-processor", typeof(IRequestPreProcessor<>)),
            ("Void request post-processor", typeof(IRequestPostProcessor<>)),
            ("Response request post-processor", typeof(IRequestPostProcessor<,>)),
            ("Void request exception action", typeof(IRequestExceptionAction<,>)),
            ("Response request exception action", typeof(IRequestExceptionAction<,,>)),
            ("Void request exception handler", typeof(IRequestExceptionHandler<,>)),
            ("Response request exception handler", typeof(IRequestExceptionHandler<,,>)));
        var mappingRules = GetRegistrations(descriptors, "Mapping rule", typeof(IObjectMappingRule));
        var mappingPlans = GetMappingPlans();
        var projections = GetProjectionRegistrations(descriptors);

        var findings = new List<AstraFlowDiagnosticFinding>();
        AddInfoFindings(findings, requestHandlers, notificationHandlers, pipelineBehaviors, mappingRules, mappingPlans, projections);
        AddDuplicateRequestHandlerFindings(findings, descriptors);
        AddUnsafeLifetimeFindings(findings, requestHandlers, notificationHandlers, pipelineBehaviors, mappingRules, projections);
        AddMappingPlanFindings(findings, mappingPlans);

        if (_options.ValidateRequestCoverage)
            AddRequestCoverageFindings(findings, descriptors);

        if (_options.ValidateMappingCatalog)
            AddMappingValidationFindings(findings);

        AddProjectionValidationFindings(findings);

        var orderedFindings = findings
            .OrderByDescending(f => f.Severity)
            .ThenBy(f => f.Code, StringComparer.Ordinal)
            .ThenBy(f => f.Subject, StringComparer.Ordinal)
            .ThenBy(f => f.Message, StringComparer.Ordinal)
            .ToArray();

        var summary = new AstraFlowDiagnosticsSummary(
            requestHandlers.Count,
            notificationHandlers.Count,
            pipelineBehaviors.Count,
            mappingRules.Count,
            mappingPlans.Count,
            projections.Count,
            orderedFindings.Count(f => f.Severity == DiagnosticSeverity.Info),
            orderedFindings.Count(f => f.Severity == DiagnosticSeverity.Warning),
            orderedFindings.Count(f => f.Severity == DiagnosticSeverity.Error),
            orderedFindings.Count(f => f.Severity == DiagnosticSeverity.Fatal));

        return new AstraFlowDiagnosticReport(
            requestHandlers,
            notificationHandlers,
            pipelineBehaviors,
            mappingRules,
            mappingPlans,
            projections,
            orderedFindings,
            summary);
    }

    public AstraFlowManifest CreateFlowManifest()
    {
        var registrations = new List<AstraFlowManifestRegistration>();
        var relationships = new List<AstraFlowManifestRelationship>();
        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        var pipelineOrders = new Dictionary<Type, int>();

        foreach (var descriptor in _snapshot.Descriptors)
        {
            if (!TryGetManifestCategory(descriptor.ServiceType, out var category, out var relationshipKind, out var isPipeline))
            {
                continue;
            }

            if (category == "projection")
            {
                continue;
            }

            var implementationType = GetImplementationType(descriptor);
            var serviceTypeName = GetDisplayName(descriptor.ServiceType);
            var implementationTypeName = implementationType is null ? null : GetDisplayName(implementationType);
            var lifetime = descriptor.Lifetime.ToString();
            int? order = null;
            if (isPipeline)
            {
                pipelineOrders.TryGetValue(descriptor.ServiceType, out var currentOrder);
                order = currentOrder;
                pipelineOrders[descriptor.ServiceType] = currentOrder + 1;
            }
            var identity = $"{category}|{serviceTypeName}|{implementationTypeName}";
            occurrences.TryGetValue(identity, out var occurrence);
            occurrences[identity] = occurrence + 1;
            var id = $"registration|{identity}|{occurrence}";
            var registration = new AstraFlowManifestRegistration(
                id,
                category,
                serviceTypeName,
                implementationTypeName,
                lifetime,
                order,
                new AstraFlowManifestProvenance("service-descriptor-snapshot", "known"));
            registrations.Add(registration);

            if (relationshipKind is not null && descriptor.ServiceType.IsGenericType)
            {
                var genericArguments = descriptor.ServiceType.GetGenericArguments();
                if (genericArguments.Length > 0)
                {
                    var source = GetDisplayName(genericArguments[0]);
                    var target = implementationTypeName ?? "unknown";
                    var confidence = implementationTypeName is null ? "unknown" : "known";
                    relationships.Add(new AstraFlowManifestRelationship(
                        $"relationship|{relationshipKind}|{id}",
                        relationshipKind,
                        source,
                        target,
                        order,
                        new AstraFlowManifestProvenance("service-descriptor-snapshot", confidence)));
                }
            }
        }

        var projectionOccurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var projection in GetFlowManifestProjections())
        {
            var serviceTypeName = GetDisplayName(projection.ServiceType);
            var implementationTypeName = projection.ImplementationType is null
                ? null
                : GetDisplayName(projection.ImplementationType);
            var source = GetDisplayName(projection.SourceType);
            var destination = GetDisplayName(projection.DestinationType);
            var identity = $"projection|{serviceTypeName}|{implementationTypeName}|{projection.Name}";
            projectionOccurrences.TryGetValue(identity, out var occurrence);
            projectionOccurrences[identity] = occurrence + 1;
            var id = $"registration|{identity}|{occurrence}";
            registrations.Add(new AstraFlowManifestRegistration(
                id,
                "projection",
                serviceTypeName,
                implementationTypeName,
                projection.Lifetime.ToString(),
                null,
                new AstraFlowManifestProvenance(projection.Provenance, projection.Confidence),
                projection.Name));
            relationships.Add(new AstraFlowManifestRelationship(
                $"relationship|projects-to|{id}",
                "projects-to",
                source,
                destination,
                null,
                new AstraFlowManifestProvenance(projection.Provenance, "known")));
        }

        var planOccurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        var mappingPlans = GetMappingPlans()
            .OrderBy(plan => plan.SourceType, StringComparer.Ordinal)
            .ThenBy(plan => plan.DestinationType, StringComparer.Ordinal)
            .ThenBy(plan => string.Join("|", plan.Members
                .OrderBy(member => member.DestinationMember, StringComparer.Ordinal)
                .Select(member => $"{member.DestinationMember}:{member.SourceMember}:{member.Decision}")), StringComparer.Ordinal)
            .Select(plan =>
            {
                var source = plan.SourceType;
                var destination = plan.DestinationType;
                var pair = $"{source}|{destination}";
                planOccurrences.TryGetValue(pair, out var occurrence);
                planOccurrences[pair] = occurrence + 1;
                var id = $"mapping|{pair}|{occurrence}";
                var members = plan.Members
                    .Select(member => new AstraFlowManifestMappingMember(
                        $"{id}|{member.DestinationMember}",
                        member.DestinationMember,
                        member.SourceMember,
                        member.Decision))
                    .OrderBy(member => member.Id, StringComparer.Ordinal)
                    .ToArray();

                relationships.Add(new AstraFlowManifestRelationship(
                    $"relationship|maps-to|{source}|{destination}|{occurrence}",
                    "maps-to",
                    source,
                    destination,
                    null,
                    new AstraFlowManifestProvenance("mapping-plan-provider", "known")));

                return new AstraFlowManifestMappingPlan(
                    id,
                    source,
                    destination,
                    members,
                    new AstraFlowManifestProvenance("mapping-plan-provider", "known"));
            })
            .OrderBy(plan => plan.Id, StringComparer.Ordinal)
            .ToArray();

        return new AstraFlowManifest(
            "astraflow.flow-manifest",
            1,
            "partial",
            "service-descriptor-snapshot-and-mapping-plan-providers",
            registrations.OrderBy(registration => registration.Id, StringComparer.Ordinal).ToArray(),
            relationships.OrderBy(relationship => relationship.Id, StringComparer.Ordinal).ToArray(),
            mappingPlans);
    }

    private IReadOnlyList<FlowManifestProjectionRegistration> GetFlowManifestProjections()
    {
        var capturedMetadata = _snapshot.Descriptors
            .Where(descriptor => descriptor.ServiceType == typeof(ProjectionDescriptor))
            .Select(descriptor => descriptor.ImplementationInstance)
            .OfType<ProjectionDescriptor>()
            .ToArray();
        var capturedByKey = capturedMetadata
            .GroupBy(ProjectionDescriptorKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var resolvedByKey = new Dictionary<string, Queue<ProjectionRegistration>>(StringComparer.Ordinal);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var registry = scope.ServiceProvider.GetService<IProjectionRegistry>();
            if (registry is not null)
            {
                foreach (var registration in registry.Registrations)
                {
                    var key = ProjectionRegistrationKey(registration);
                    if (!capturedByKey.TryGetValue(key, out var remaining) || remaining == 0)
                    {
                        continue;
                    }

                    if (!resolvedByKey.TryGetValue(key, out var matches))
                    {
                        matches = new Queue<ProjectionRegistration>();
                        resolvedByKey.Add(key, matches);
                    }

                    matches.Enqueue(registration);
                    capturedByKey[key] = remaining - 1;
                }
            }
        }
        catch (InvalidOperationException)
        {
            // Use the captured type metadata when a projection registry cannot be resolved.
        }

        var projections = new List<FlowManifestProjectionRegistration>();
        foreach (var registration in capturedMetadata)
        {
            var key = ProjectionDescriptorKey(registration);
            var resolved = resolvedByKey.TryGetValue(key, out var matches) && matches.Count > 0
                ? matches.Dequeue()
                : new ProjectionRegistration(
                    registration.SourceType,
                    registration.DestinationType,
                    null,
                    registration.ParameterType,
                    registration.ServiceType,
                    registration.ImplementationType,
                    registration.Lifetime);
            projections.Add(new FlowManifestProjectionRegistration(
                resolved.SourceType,
                resolved.DestinationType,
                resolved.ParameterType,
                resolved.Name,
                resolved.ServiceType,
                resolved.ImplementationType,
                resolved.Lifetime,
                "projection-registration-snapshot",
                "known"));
        }

        var remainingDescriptorCounts = capturedMetadata
            .GroupBy(registration => registration.ServiceType)
            .ToDictionary(group => group.Key, group => group.Count());
        foreach (var descriptor in _snapshot.Descriptors)
        {
            if (!IsServiceMatch(descriptor.ServiceType, typeof(IProjection<,>)) &&
                !IsServiceMatch(descriptor.ServiceType, typeof(IParameterizedProjection<,,>)))
            {
                continue;
            }

            if (remainingDescriptorCounts.TryGetValue(descriptor.ServiceType, out var remaining) && remaining > 0)
            {
                remainingDescriptorCounts[descriptor.ServiceType] = remaining - 1;
                continue;
            }

            var arguments = descriptor.ServiceType.GetGenericArguments();
            if (arguments.Length < 2)
            {
                continue;
            }

            var implementationType = GetImplementationType(descriptor);
            projections.Add(new FlowManifestProjectionRegistration(
                arguments[0],
                arguments[1],
                arguments.Length > 2 ? arguments[2] : null,
                null,
                descriptor.ServiceType,
                implementationType,
                descriptor.Lifetime,
                "service-descriptor-snapshot",
                implementationType is null ? "unknown" : "known"));
        }

        return projections
            .OrderBy(projection => GetDisplayName(projection.SourceType), StringComparer.Ordinal)
            .ThenBy(projection => GetDisplayName(projection.DestinationType), StringComparer.Ordinal)
            .ThenBy(projection => projection.Name, StringComparer.Ordinal)
            .ThenBy(projection => GetDisplayName(projection.ServiceType), StringComparer.Ordinal)
            .ThenBy(projection => projection.ImplementationType is null ? "" : GetDisplayName(projection.ImplementationType), StringComparer.Ordinal)
            .ThenBy(projection => projection.Lifetime)
            .ToArray();
    }

    private static string ProjectionRegistrationKey(ProjectionRegistration registration)
    {
        return string.Join("|",
            GetDisplayName(registration.SourceType),
            GetDisplayName(registration.DestinationType),
            registration.ParameterType is null ? "" : GetDisplayName(registration.ParameterType),
            GetDisplayName(registration.ServiceType),
            GetDisplayName(registration.ImplementationType),
            registration.Lifetime.ToString());
    }

    private static string ProjectionDescriptorKey(ProjectionDescriptor registration)
    {
        return string.Join("|",
            GetDisplayName(registration.SourceType),
            GetDisplayName(registration.DestinationType),
            registration.ParameterType is null ? "" : GetDisplayName(registration.ParameterType),
            GetDisplayName(registration.ServiceType),
            GetDisplayName(registration.ImplementationType),
            registration.Lifetime.ToString());
    }

    public string CreateFlowManifestJson(JsonSerializerOptions? jsonOptions = null)
    {
        return JsonSerializer.Serialize(
            CreateFlowManifest(),
            jsonOptions ?? new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            });
    }

    /// <inheritdoc />
    public string CreateJsonReport(JsonSerializerOptions? jsonOptions = null)
    {
        return JsonSerializer.Serialize(
            CreateReport(),
            jsonOptions ?? new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            });
    }

    /// <inheritdoc />
    public string CreateMarkdownReport()
    {
        var report = CreateReport();
        var builder = new StringBuilder();

        builder.AppendLine("# AstraFlow Diagnostics Report");
        builder.AppendLine();
        builder.AppendLine("## Summary");
        builder.AppendLine();
        builder.AppendLine("| Metric | Count |");
        builder.AppendLine("| --- | ---: |");
        builder.AppendLine($"| Request handlers | {report.Summary.RequestHandlerCount} |");
        builder.AppendLine($"| Notification handlers | {report.Summary.NotificationHandlerCount} |");
        builder.AppendLine($"| Pipeline behaviors | {report.Summary.PipelineBehaviorCount} |");
        builder.AppendLine($"| Mapping rules | {report.Summary.MappingRuleCount} |");
        builder.AppendLine($"| Projections | {report.Summary.ProjectionCount} |");
        builder.AppendLine($"| Info findings | {report.Summary.InfoCount} |");
        builder.AppendLine($"| Warning findings | {report.Summary.WarningCount} |");
        builder.AppendLine($"| Error findings | {report.Summary.ErrorCount} |");
        builder.AppendLine($"| Fatal findings | {report.Summary.FatalCount} |");
        builder.AppendLine();

        AppendFindings(builder, report.Findings);
        AppendRegistrations(builder, "Request Handlers", report.RequestHandlers);
        AppendRegistrations(builder, "Notification Handlers", report.NotificationHandlers);
        AppendRegistrations(builder, "Pipeline Behaviors", report.PipelineBehaviors);
        AppendRegistrations(builder, "Mapping Rules", report.MappingRules);
        AppendMappingPlans(builder, report.MappingPlans);
        AppendRegistrations(builder, "Projections", report.Projections);

        return builder.ToString();
    }

    private static IReadOnlyList<AstraFlowDiagnosticRegistration> GetRegistrations(
        IEnumerable<ServiceDescriptor> descriptors,
        string category,
        Type openServiceType)
    {
        return GetRegistrations(descriptors, (category, openServiceType));
    }

    private static IReadOnlyList<AstraFlowDiagnosticRegistration> GetRegistrations(
        IEnumerable<ServiceDescriptor> descriptors,
        params (string Category, Type OpenServiceType)[] serviceTypes)
    {
        return descriptors
            .SelectMany(d => serviceTypes
                .Where(serviceType => IsServiceMatch(d.ServiceType, serviceType.OpenServiceType))
                .Select(serviceType => new AstraFlowDiagnosticRegistration(
                    serviceType.Category,
                    GetDisplayName(d.ServiceType),
                    GetImplementationType(d) is { } implementationType ? GetDisplayName(implementationType) : null,
                    d.Lifetime)))
            .ToArray();
    }

    private IReadOnlyList<AstraFlowDiagnosticRegistration> GetProjectionRegistrations(
        IReadOnlyCollection<ServiceDescriptor> descriptors)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var registry = scope.ServiceProvider.GetService<IProjectionRegistry>();
            if (registry is not null)
            {
                return registry.Registrations
                    .Select(registration => new AstraFlowDiagnosticRegistration(
                        "Projection",
                        registration.Name is null
                            ? GetDisplayName(registration.ServiceType)
                            : $"{GetDisplayName(registration.ServiceType)} [name: {registration.Name}]",
                        GetDisplayName(registration.ImplementationType),
                        registration.Lifetime))
                    .OrderBy(r => r.ServiceType, StringComparer.Ordinal)
                    .ThenBy(r => r.ImplementationType, StringComparer.Ordinal)
                    .ThenBy(r => r.Lifetime)
                    .ToArray();
            }
        }
        catch (InvalidOperationException)
        {
            // Fall back to raw DI descriptors when the mapper registry cannot be resolved.
        }

        return GetRegistrations(descriptors, "Projection", typeof(IProjection<,>));
    }

    private IReadOnlyList<MappingPlan> GetMappingPlans()
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            return scope.ServiceProvider
                .GetServices<IMappingPlanProvider>()
                .SelectMany(provider => provider.GetMappingPlans())
                .OrderBy(plan => plan.SourceType, StringComparer.Ordinal)
                .ThenBy(plan => plan.DestinationType, StringComparer.Ordinal)
                .ToArray();
        }
        catch (InvalidOperationException)
        {
            return Array.Empty<MappingPlan>();
        }
    }

    private void AddInfoFindings(
        ICollection<AstraFlowDiagnosticFinding> findings,
        IReadOnlyCollection<AstraFlowDiagnosticRegistration> requestHandlers,
        IReadOnlyCollection<AstraFlowDiagnosticRegistration> notificationHandlers,
        IReadOnlyCollection<AstraFlowDiagnosticRegistration> pipelineBehaviors,
        IReadOnlyCollection<AstraFlowDiagnosticRegistration> mappingRules,
        IReadOnlyCollection<MappingPlan> mappingPlans,
        IReadOnlyCollection<AstraFlowDiagnosticRegistration> projections)
    {
        if (!_options.IncludeInfoFindings)
            return;

        findings.Add(new AstraFlowDiagnosticFinding(
            DiagnosticSeverity.Info,
            "AFD000",
            $"Discovered {requestHandlers.Count} request handlers, {notificationHandlers.Count} notification handlers, {pipelineBehaviors.Count} pipeline behaviors, {mappingRules.Count} mapping rules, {mappingPlans.Count} mapping plans, and {projections.Count} projections."));
    }

    private static void AddMappingPlanFindings(
        ICollection<AstraFlowDiagnosticFinding> findings,
        IEnumerable<MappingPlan> mappingPlans)
    {
        foreach (var plan in mappingPlans)
        {
            foreach (var finding in plan.Findings)
            {
                findings.Add(new AstraFlowDiagnosticFinding(
                    finding.Severity switch
                    {
                        MappingPlanFindingSeverity.Error => DiagnosticSeverity.Error,
                        MappingPlanFindingSeverity.Warning => DiagnosticSeverity.Warning,
                        _ => DiagnosticSeverity.Info
                    },
                    finding.Code,
                    finding.Message,
                    $"{plan.SourceType} -> {plan.DestinationType}" +
                    (string.IsNullOrWhiteSpace(finding.Member) ? "" : $" [{finding.Member}]")));
            }
        }
    }

    private static void AddDuplicateRequestHandlerFindings(
        ICollection<AstraFlowDiagnosticFinding> findings,
        IEnumerable<ServiceDescriptor> descriptors)
    {
        var duplicates = descriptors
            .Where(d =>
                IsServiceMatch(d.ServiceType, typeof(IRequestHandler<,>)) ||
                IsServiceMatch(d.ServiceType, typeof(IRequestHandler<>)) ||
                IsServiceMatch(d.ServiceType, typeof(IStreamRequestHandler<,>)))
            .GroupBy(d => d.ServiceType)
            .Where(g => g.Select(GetImplementationType).Where(t => t is not null).Distinct().Skip(1).Any())
            .ToArray();

        foreach (var duplicate in duplicates)
        {
            var implementations = string.Join(
                ", ",
                duplicate
                    .Select(GetImplementationType)
                    .Where(t => t is not null)
                    .Distinct()
                    .Select(t => GetDisplayName(t!))
                    .OrderBy(name => name, StringComparer.Ordinal));

            findings.Add(new AstraFlowDiagnosticFinding(
                DiagnosticSeverity.Error,
                "AFD101",
                $"Multiple request handlers are registered for {GetDisplayName(duplicate.Key)}: {implementations}.",
                GetDisplayName(duplicate.Key)));
        }
    }

    private static void AddUnsafeLifetimeFindings(
        ICollection<AstraFlowDiagnosticFinding> findings,
        params IReadOnlyCollection<AstraFlowDiagnosticRegistration>[] registrationGroups)
    {
        foreach (var registration in registrationGroups.SelectMany(g => g))
        {
            if (registration.Lifetime != ServiceLifetime.Singleton)
                continue;

            findings.Add(new AstraFlowDiagnosticFinding(
                DiagnosticSeverity.Warning,
                "AFD201",
                $"{registration.Category} {registration.ImplementationType ?? registration.ServiceType} is registered as singleton. Scoped lifetime is the recommended default for AstraFlow handlers, behaviors, and mapping rules.",
                registration.ImplementationType ?? registration.ServiceType));
        }
    }

    private void AddRequestCoverageFindings(
        ICollection<AstraFlowDiagnosticFinding> findings,
        IReadOnlyCollection<ServiceDescriptor> descriptors)
    {
        var handlerServiceTypes = new HashSet<Type>(descriptors
            .Where(d =>
                IsServiceMatch(d.ServiceType, typeof(IRequestHandler<,>)) ||
                IsServiceMatch(d.ServiceType, typeof(IRequestHandler<>)) ||
                IsServiceMatch(d.ServiceType, typeof(IStreamRequestHandler<,>)))
            .Select(d => d.ServiceType));

        var assemblies = GetDiagnosticAssemblies(descriptors);
        var requestTypes = assemblies
            .SelectMany(GetLoadableTypes)
            .Where(t => t is { IsAbstract: false, IsInterface: false, ContainsGenericParameters: false })
            .Select(t => new
            {
                RequestType = t,
                RequestInterfaces = t.GetInterfaces()
                    .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>))
                    .Distinct()
                    .ToArray(),
                StreamInterfaces = t.GetInterfaces()
                    .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IStreamRequest<>))
                    .Distinct()
                    .ToArray(),
                HasVoidRequest = typeof(IRequest).IsAssignableFrom(t)
            })
            .Where(r => r.RequestInterfaces.Length != 0 || r.StreamInterfaces.Length != 0 || r.HasVoidRequest)
            .OrderBy(r => r.RequestType.FullName, StringComparer.Ordinal)
            .ToArray();

        foreach (var request in requestTypes.Where(r =>
            r.RequestInterfaces.Length + r.StreamInterfaces.Length + (r.HasVoidRequest ? 1 : 0) > 1))
        {
            var contracts = string.Join(
                ", ",
                request.RequestInterfaces
                    .Concat(request.StreamInterfaces)
                    .Select(GetDisplayName)
                    .Concat(request.HasVoidRequest ? new[] { GetDisplayName(typeof(IRequest)) } : Array.Empty<string>())
                    .OrderBy(value => value, StringComparer.Ordinal));
            findings.Add(new AstraFlowDiagnosticFinding(
                DiagnosticSeverity.Error,
                "AFD102",
                $"{GetDisplayName(request.RequestType)} implements multiple request contracts: {contracts}.",
                GetDisplayName(request.RequestType)));
        }

        foreach (var request in requestTypes.Where(r =>
            r.RequestInterfaces.Length + r.StreamInterfaces.Length + (r.HasVoidRequest ? 1 : 0) == 1))
        {
            Type handlerType;
            Type? responseType = null;

            if (request.HasVoidRequest)
            {
                handlerType = typeof(IRequestHandler<>).MakeGenericType(request.RequestType);
            }
            else if (request.RequestInterfaces.Length == 1)
            {
                responseType = request.RequestInterfaces[0].GetGenericArguments()[0];
                handlerType = typeof(IRequestHandler<,>).MakeGenericType(request.RequestType, responseType);
            }
            else
            {
                responseType = request.StreamInterfaces[0].GetGenericArguments()[0];
                handlerType = typeof(IStreamRequestHandler<,>).MakeGenericType(request.RequestType, responseType);
            }

            if (handlerServiceTypes.Contains(handlerType))
                continue;

            var responseMessage = responseType is null ? "" : $" returning {GetDisplayName(responseType)}";
            findings.Add(new AstraFlowDiagnosticFinding(
                DiagnosticSeverity.Error,
                "AFD103",
                $"No request handler is registered for {GetDisplayName(request.RequestType)}{responseMessage}.",
                GetDisplayName(request.RequestType)));
        }
    }

    private void AddMappingValidationFindings(ICollection<AstraFlowDiagnosticFinding> findings)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var validator = scope.ServiceProvider.GetService<IObjectMappingValidator>();
            if (validator is null)
                return;

            var options = scope.ServiceProvider.GetService<IOptions<MappingOptions>>()?.Value
                ?? new MappingOptions();
            validator.Validate(options);
        }
        catch (Exception ex)
        {
            findings.Add(new AstraFlowDiagnosticFinding(
                DiagnosticSeverity.Error,
                "AFD301",
                $"Mapper catalog validation failed: {ex.Message}",
                ex.GetType().FullName));
        }
    }

    private void AddProjectionValidationFindings(ICollection<AstraFlowDiagnosticFinding> findings)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var validator = scope.ServiceProvider.GetService<IProjectionValidator>();
            if (validator is null)
                return;

            var options = scope.ServiceProvider.GetService<IOptions<MappingOptions>>()?.Value
                ?? new MappingOptions();
            var report = validator.Validate(options);
            foreach (var finding in report.Findings)
            {
                findings.Add(new AstraFlowDiagnosticFinding(
                    finding.Severity == ProjectionValidationMode.Error
                        ? DiagnosticSeverity.Error
                        : DiagnosticSeverity.Warning,
                    finding.Code,
                    finding.Message,
                    GetProjectionSubject(finding)));
            }
        }
        catch (Exception ex)
        {
            findings.Add(new AstraFlowDiagnosticFinding(
                DiagnosticSeverity.Error,
                "AFD302",
                $"Projection validation failed: {ex.Message}",
                ex.GetType().FullName));
        }
    }

    private IReadOnlyCollection<Assembly> GetDiagnosticAssemblies(IEnumerable<ServiceDescriptor> descriptors)
    {
        return _options.AssemblyMarkerTypes
            .Where(t => t is not null)
            .Select(t => t.Assembly)
            .Concat(descriptors.Select(GetImplementationType).Where(t => t is not null).Select(t => t!.Assembly))
            .Distinct()
            .OrderBy(a => a.FullName, StringComparer.Ordinal)
            .ToArray();
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(type => type is not null)!;
        }
    }

    private static bool IsServiceMatch(Type serviceType, Type openServiceType)
    {
        if (serviceType == openServiceType)
            return true;

        if (serviceType.IsGenericTypeDefinition)
            return serviceType == openServiceType;

        return serviceType.IsGenericType && serviceType.GetGenericTypeDefinition() == openServiceType;
    }

    private static bool TryGetManifestCategory(
        Type serviceType,
        out string category,
        out string? relationshipKind,
        out bool isPipeline)
    {
        isPipeline = false;
        if (IsServiceMatch(serviceType, typeof(IRequestHandler<,>)))
        {
            category = "request-handler";
            relationshipKind = "handles-request";
        }
        else if (IsServiceMatch(serviceType, typeof(IRequestHandler<>)))
        {
            category = "void-request-handler";
            relationshipKind = "handles-request";
        }
        else if (IsServiceMatch(serviceType, typeof(IStreamRequestHandler<,>)))
        {
            category = "stream-request-handler";
            relationshipKind = "handles-stream-request";
        }
        else if (IsServiceMatch(serviceType, typeof(INotificationHandler<>)))
        {
            category = "notification-handler";
            relationshipKind = "handles-notification";
        }
        else if (IsServiceMatch(serviceType, typeof(IPipelineBehavior<,>)))
        {
            category = "pipeline-behavior";
            relationshipKind = "pipeline-behavior";
            isPipeline = true;
        }
        else if (IsServiceMatch(serviceType, typeof(IRequestPipelineBehavior<>)))
        {
            category = "void-pipeline-behavior";
            relationshipKind = "pipeline-behavior";
            isPipeline = true;
        }
        else if (IsServiceMatch(serviceType, typeof(IStreamPipelineBehavior<,>)))
        {
            category = "stream-pipeline-behavior";
            relationshipKind = "pipeline-behavior";
            isPipeline = true;
        }
        else if (IsServiceMatch(serviceType, typeof(IRequestPreProcessor<>)))
        {
            category = "request-pre-processor";
            relationshipKind = "pre-processes-request";
            isPipeline = true;
        }
        else if (IsServiceMatch(serviceType, typeof(IRequestPostProcessor<>)))
        {
            category = "void-request-post-processor";
            relationshipKind = "post-processes-request";
            isPipeline = true;
        }
        else if (IsServiceMatch(serviceType, typeof(IRequestPostProcessor<,>)))
        {
            category = "response-request-post-processor";
            relationshipKind = "post-processes-request";
            isPipeline = true;
        }
        else if (IsServiceMatch(serviceType, typeof(IRequestExceptionAction<,>)))
        {
            category = "void-request-exception-action";
            relationshipKind = "acts-on-request-exception";
            isPipeline = true;
        }
        else if (IsServiceMatch(serviceType, typeof(IRequestExceptionAction<,,>)))
        {
            category = "response-request-exception-action";
            relationshipKind = "acts-on-request-exception";
            isPipeline = true;
        }
        else if (IsServiceMatch(serviceType, typeof(IRequestExceptionHandler<,>)))
        {
            category = "void-request-exception-handler";
            relationshipKind = "handles-request-exception";
            isPipeline = true;
        }
        else if (IsServiceMatch(serviceType, typeof(IRequestExceptionHandler<,,>)))
        {
            category = "response-request-exception-handler";
            relationshipKind = "handles-request-exception";
            isPipeline = true;
        }
        else if (IsServiceMatch(serviceType, typeof(IProjection<,>)))
        {
            category = "projection";
            relationshipKind = "projects-to";
        }
        else if (IsServiceMatch(serviceType, typeof(IObjectMappingRule)))
        {
            category = "mapping-rule";
            relationshipKind = null;
        }
        else
        {
            category = "";
            relationshipKind = null;
            return false;
        }

        return true;
    }

    private static Type? GetImplementationType(ServiceDescriptor descriptor)
    {
        if (descriptor.ImplementationType is not null)
            return descriptor.ImplementationType;

        return descriptor.ImplementationInstance?.GetType();
    }

    private static string GetDisplayName(Type type)
    {
        if (!type.IsGenericType)
            return type.FullName ?? type.Name;

        var genericName = type.GetGenericTypeDefinition().FullName ?? type.Name;
        var tickIndex = genericName.IndexOf('`');
        if (tickIndex >= 0)
            genericName = genericName.Substring(0, tickIndex);

        var arguments = string.Join(", ", type.GetGenericArguments().Select(GetDisplayName));
        return $"{genericName}<{arguments}>";
    }

    private static string GetProjectionSubject(ProjectionValidationFinding finding)
    {
        var source = finding.SourceType is null ? "unknown" : GetDisplayName(finding.SourceType);
        var destination = finding.DestinationType is null ? "unknown" : GetDisplayName(finding.DestinationType);
        var name = string.IsNullOrWhiteSpace(finding.ProjectionName) ? "" : $" [{finding.ProjectionName}]";
        return $"{source} -> {destination}{name}";
    }

    private static void AppendFindings(
        StringBuilder builder,
        IReadOnlyCollection<AstraFlowDiagnosticFinding> findings)
    {
        builder.AppendLine("## Findings");
        builder.AppendLine();

        if (findings.Count == 0)
        {
            builder.AppendLine("No findings.");
            builder.AppendLine();
            return;
        }

        builder.AppendLine("| Severity | Code | Subject | Message |");
        builder.AppendLine("| --- | --- | --- | --- |");
        foreach (var finding in findings)
        {
            builder.AppendLine($"| {finding.Severity} | {finding.Code} | {EscapeMarkdown(finding.Subject)} | {EscapeMarkdown(finding.Message)} |");
        }

        builder.AppendLine();
    }

    private static void AppendRegistrations(
        StringBuilder builder,
        string title,
        IReadOnlyCollection<AstraFlowDiagnosticRegistration> registrations)
    {
        builder.AppendLine($"## {title}");
        builder.AppendLine();

        if (registrations.Count == 0)
        {
            builder.AppendLine("None discovered.");
            builder.AppendLine();
            return;
        }

        builder.AppendLine("| Service | Implementation | Lifetime |");
        builder.AppendLine("| --- | --- | --- |");
        foreach (var registration in registrations)
        {
            builder.AppendLine($"| {EscapeMarkdown(registration.ServiceType)} | {EscapeMarkdown(registration.ImplementationType)} | {registration.Lifetime} |");
        }

        builder.AppendLine();
    }

    private static void AppendMappingPlans(
        StringBuilder builder,
        IReadOnlyCollection<MappingPlan> plans)
    {
        builder.AppendLine("## Mapping Plans");
        builder.AppendLine();

        if (plans.Count == 0)
        {
            builder.AppendLine("None discovered.");
            builder.AppendLine();
            return;
        }

        builder.AppendLine("| Source | Destination | Destination Member | Source Member | Decision | Reason |");
        builder.AppendLine("| --- | --- | --- | --- | --- | --- |");
        foreach (var plan in plans)
        {
            foreach (var member in plan.Members)
            {
                builder.AppendLine($"| {EscapeMarkdown(plan.SourceType)} | {EscapeMarkdown(plan.DestinationType)} | {EscapeMarkdown(member.DestinationMember)} | {EscapeMarkdown(member.SourceMember)} | {EscapeMarkdown(member.Decision)} | {EscapeMarkdown(member.Reason)} |");
            }
        }

        builder.AppendLine();
    }

    private static string EscapeMarkdown(string? value)
    {
        if (value is null || string.IsNullOrWhiteSpace(value))
            return "";

        return value.Replace("|", "\\|");
    }

    private sealed record FlowManifestProjectionRegistration(
        Type SourceType,
        Type DestinationType,
        Type? ParameterType,
        string? Name,
        Type ServiceType,
        Type? ImplementationType,
        ServiceLifetime Lifetime,
        string Provenance,
        string Confidence);
}

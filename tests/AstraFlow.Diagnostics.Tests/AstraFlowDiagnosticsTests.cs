using System.Linq.Expressions;
using AstraFlow.Diagnostics;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using AstraFlow.Assertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AstraFlow.Diagnostics.Tests;

public sealed class AstraFlowDiagnosticsTests
{
    [Fact]
    public void CreateReport_WithRegisteredServices_ReportsCountsAndInfoFinding()
    {
        var services = CreateBaseServices();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        var report = reporter.CreateReport();

        report.Summary.RequestHandlerCount.Should().Be(1);
        report.Summary.NotificationHandlerCount.Should().Be(1);
        report.Summary.PipelineBehaviorCount.Should().Be(7);
        report.Summary.MappingRuleCount.Should().Be(1);
        report.Summary.ProjectionCount.Should().Be(1);
        report.Summary.HasErrors.Should().BeFalse();
        report.Findings.Should().Contain(f => f.Code == "AFD000" && f.Severity == DiagnosticSeverity.Info);
    }

    [Fact]
    public void CreateReport_WithMediatorCrossCuttingRegistrations_ReportsTypesWithoutPayloadValues()
    {
        var services = CreateBaseServices();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        var report = reporter.CreateReport();
        var markdown = reporter.CreateMarkdownReport();

        report.PipelineBehaviors.Should().Contain(r => r.Category == "Request pre-processor");
        report.PipelineBehaviors.Should().Contain(r => r.Category == "Response request post-processor");
        report.PipelineBehaviors.Should().Contain(r => r.Category == "Response request exception action");
        report.PipelineBehaviors.Should().Contain(r => r.Category == "Response request exception handler");
        report.NotificationHandlers.Should().Contain(r => r.ImplementationType!.Contains(nameof(PingNotificationHandler), StringComparison.Ordinal));
        markdown.Should().NotContain("secret-payload-value");
    }

    [Fact]
    public void CreateReport_WithOrderSensitiveMediatorRegistrations_PreservesDependencyInjectionOrder()
    {
        var services = new ServiceCollection();
        services.AddScoped<INotificationHandler<PingNotification>, ZFirstNotificationHandler>();
        services.AddScoped<INotificationHandler<PingNotification>, ASecondNotificationHandler>();
        services.AddScoped<IRequestPreProcessor<PingRequest>, ZFirstPreProcessor>();
        services.AddScoped<IRequestPreProcessor<PingRequest>, ASecondPreProcessor>();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        var report = reporter.CreateReport();
        var markdown = reporter.CreateMarkdownReport();
        var notificationImplementations = report.NotificationHandlers.Select(r => r.ImplementationType).ToArray();
        var pipelineImplementations = report.PipelineBehaviors.Select(r => r.ImplementationType).ToArray();

        notificationImplementations.Should().HaveCount(2);
        notificationImplementations[0].Should().Contain(nameof(ZFirstNotificationHandler));
        notificationImplementations[1].Should().Contain(nameof(ASecondNotificationHandler));
        pipelineImplementations.Should().HaveCount(2);
        pipelineImplementations[0].Should().Contain(nameof(ZFirstPreProcessor));
        pipelineImplementations[1].Should().Contain(nameof(ASecondPreProcessor));
        markdown.IndexOf(nameof(ZFirstNotificationHandler), StringComparison.Ordinal)
            .Should().BeLessThan(markdown.IndexOf(nameof(ASecondNotificationHandler), StringComparison.Ordinal));
        markdown.IndexOf(nameof(ZFirstPreProcessor), StringComparison.Ordinal)
            .Should().BeLessThan(markdown.IndexOf(nameof(ASecondPreProcessor), StringComparison.Ordinal));
    }

    [Fact]
    public void CreateReport_WithDuplicateRequestHandlers_ReportsError()
    {
        var services = CreateBaseServices();
        services.AddScoped<IRequestHandler<PingRequest, string>, DuplicatePingHandler>();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        var report = reporter.CreateReport();

        report.Summary.HasErrors.Should().BeTrue();
        report.Findings.Should().Contain(f =>
            f.Code == "AFD101" &&
            f.Severity == DiagnosticSeverity.Error &&
            f.Message.Contains(nameof(PingRequest), StringComparison.Ordinal));
    }

    [Fact]
    public void CreateReport_WithMissingRequestHandler_ReportsError()
    {
        var services = CreateBaseServices();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.AssemblyMarkerTypes.Add(typeof(MissingHandlerRequest));
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        var report = reporter.CreateReport();

        report.Findings.Should().Contain(f =>
            f.Code == "AFD103" &&
            f.Severity == DiagnosticSeverity.Error &&
            f.Message.Contains(nameof(MissingHandlerRequest), StringComparison.Ordinal));
    }

    [Fact]
    public void CreateReport_WithSingletonHandler_ReportsWarning()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IRequestHandler<PingRequest, string>, PingHandler>();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        var report = reporter.CreateReport();

        report.Findings.Should().Contain(f =>
            f.Code == "AFD201" &&
            f.Severity == DiagnosticSeverity.Warning &&
            f.Message.Contains("singleton", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CreateReport_WithInvalidMapperCatalog_ReportsMapperValidationError()
    {
        var services = new ServiceCollection();
        services.AddOptions<MappingOptions>();
        services.AddScoped<IObjectMappingRule, UndeclaredMappingRule>();
        services.AddScoped<IObjectMappingValidator, AstraFlowObjectMappingValidator>();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        var report = reporter.CreateReport();

        report.Findings.Should().Contain(f =>
            f.Code == "AFD301" &&
            f.Severity == DiagnosticSeverity.Error &&
            f.Message.Contains(nameof(IDeclaredObjectMappingRule), StringComparison.Ordinal));
    }

    [Fact]
    public void CreateJsonReport_ContainsSummary()
    {
        var services = CreateBaseServices();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        var json = reporter.CreateJsonReport();

        json.Should().Contain("\"summary\"");
        json.Should().Contain("\"requestHandlerCount\"");
    }

    [Fact]
    public void CreateFlowManifest_ContainsStablePartialRegistrationSnapshot()
    {
        var services = new ServiceCollection();
        services.AddScoped<IRequestHandler<PingRequest, string>, PingHandler>();
        services.AddScoped<IPipelineBehavior<PingRequest, string>, PassThroughBehavior<PingRequest, string>>();
        services.AddScoped<IRequestPipelineBehavior<VoidPingRequest>, ManifestVoidBehavior>();
        services.AddScoped<IPipelineBehavior<PingRequest, string>, PassThroughBehavior<PingRequest, string>>();
        services.AddSingleton<IMappingPlanProvider, SampleManifestPlanProvider>();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        var manifest = reporter.CreateFlowManifest();
        var json = reporter.CreateFlowManifestJson();

        manifest.Format.Should().Be("astraflow.flow-manifest");
        manifest.SchemaVersion.Should().Be(1);
        manifest.Completeness.Should().Be("partial");
        manifest.Registrations.Should().Contain(registration => registration.Category == "request-handler");
        manifest.Relationships.Should().Contain(relationship => relationship.Kind == "handles-request");
        manifest.Relationships.Should().Contain(relationship => relationship.Kind == "maps-to");
        manifest.MappingPlans.Should().ContainSingle(plan =>
            plan.SourceType == typeof(SampleEntity).FullName &&
            plan.DestinationType == typeof(SampleResponse).FullName);
        manifest.MappingPlans.Single().Members.Should().ContainSingle(member =>
            member.DestinationMember == "Name" && member.SourceMember == "Name" && member.Decision == "mapped");
        var pipelineBehaviors = manifest.Registrations
            .Where(registration => registration.Category == "pipeline-behavior")
            .OrderBy(registration => registration.RegistrationOrder)
            .ToArray();
        pipelineBehaviors.Should().HaveCount(2);
        pipelineBehaviors.Select(registration => registration.Id).Distinct().Should().HaveCount(2);
        pipelineBehaviors[0].RegistrationOrder.Should().Be(0);
        pipelineBehaviors[1].RegistrationOrder.Should().Be(1);
        manifest.Registrations.Should().Contain(registration =>
            registration.Category == "void-pipeline-behavior" && registration.RegistrationOrder == 0);
        manifest.Relationships.Select(relationship => relationship.Id).Distinct()
            .Should().HaveCount(manifest.Relationships.Count);
        json.Should().Contain("\"format\": \"astraflow.flow-manifest\"");
        reporter.CreateFlowManifestJson().Should().Be(json);
    }

    [Fact]
    public void CreateFlowManifest_RepresentsOpenGenericMediatorRegistrations()
    {
        var services = new ServiceCollection();
        services.AddScoped(typeof(IRequestHandler<,>), typeof(OpenGenericPingHandler<,>));
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var manifest = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>().CreateFlowManifest();

        manifest.Registrations.Should().Contain(registration =>
            registration.Category == "request-handler" &&
            registration.ServiceType.Contains("IRequestHandler<TRequest, TResponse>", StringComparison.Ordinal));
        manifest.Relationships.Should().Contain(relationship =>
            relationship.Kind == "handles-request" &&
            relationship.Source == "TRequest" &&
            relationship.Provenance.Confidence == "known");
    }

    [Fact]
    public void CreateFlowManifest_ConnectsSingleArgumentMediatorContracts()
    {
        var services = new ServiceCollection();
        services.AddScoped<IRequestHandler<VoidPingRequest>, VoidPingHandler>();
        services.AddScoped<INotificationHandler<PingNotification>, PingNotificationHandler>();
        services.AddScoped<IRequestPipelineBehavior<VoidPingRequest>, ManifestVoidBehavior>();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var manifest = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>().CreateFlowManifest();

        manifest.Relationships.Should().Contain(relationship =>
            relationship.Kind == "handles-request" &&
            relationship.Source == typeof(VoidPingRequest).FullName &&
            relationship.Target.Contains(nameof(VoidPingHandler), StringComparison.Ordinal) &&
            relationship.Provenance.Confidence == "known");
        manifest.Relationships.Should().Contain(relationship =>
            relationship.Kind == "handles-notification" &&
            relationship.Source == typeof(PingNotification).FullName &&
            relationship.Target.Contains(nameof(PingNotificationHandler), StringComparison.Ordinal) &&
            relationship.Provenance.Confidence == "known");
        manifest.Relationships.Should().Contain(relationship =>
            relationship.Kind == "pipeline-behavior" &&
            relationship.Source == typeof(VoidPingRequest).FullName &&
            relationship.Target.Contains(nameof(ManifestVoidBehavior), StringComparison.Ordinal) &&
            relationship.Order == 0);
    }

    [Fact]
    public void CreateFlowManifest_IncludesRequestProcessorAndExceptionStages()
    {
        var services = CreateBaseServices();
        services.AddScoped<IRequestPostProcessor<VoidPingRequest>, VoidPingPostProcessor>();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var manifest = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>().CreateFlowManifest();
        var categories = manifest.Registrations.Select(registration => registration.Category).ToArray();

        categories.Should().Contain("request-pre-processor");
        categories.Should().Contain("void-request-post-processor");
        categories.Should().Contain("response-request-post-processor");
        categories.Should().Contain("void-request-exception-action");
        categories.Should().Contain("response-request-exception-action");
        categories.Should().Contain("void-request-exception-handler");
        categories.Should().Contain("response-request-exception-handler");
        manifest.Relationships.Should().Contain(relationship => relationship.Kind == "pre-processes-request");
        manifest.Relationships.Should().Contain(relationship => relationship.Kind == "post-processes-request");
        manifest.Relationships.Should().Contain(relationship => relationship.Kind == "acts-on-request-exception");
        manifest.Relationships.Should().Contain(relationship => relationship.Kind == "handles-request-exception");
    }

    [Fact]
    public void CreateFlowManifest_IncludesProjectionImplementationAndNameFromCapturedProjectionRegistry()
    {
        var services = new ServiceCollection();
        services.AddAstraFlowMapper(typeof(NamedManifestProjection));
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var manifest = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>().CreateFlowManifest();

        manifest.Registrations.Should().Contain(registration =>
            registration.Category == "projection" &&
            registration.ImplementationType!.Contains(nameof(SampleProjection), StringComparison.Ordinal));
        manifest.Registrations.Should().Contain(registration =>
            registration.Category == "projection" &&
            registration.ImplementationType!.Contains(nameof(NamedManifestProjection), StringComparison.Ordinal) &&
            registration.Name == "manifest-named-projection");
        manifest.Relationships.Should().Contain(relationship =>
            relationship.Kind == "projects-to" &&
            relationship.Source == typeof(SampleEntity).FullName &&
            relationship.Target == typeof(SampleResponse).FullName);
    }

    [Fact]
    public void CreateFlowManifest_GivesDuplicateProjectionRelationshipsUniqueIds()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IProjection<SampleEntity, SampleResponse>, SampleProjection>();
        services.AddSingleton<IProjection<SampleEntity, SampleResponse>, RiskyProjection>();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var manifest = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>().CreateFlowManifest();
        var projections = manifest.Registrations.Where(registration => registration.Category == "projection").ToArray();
        var relationships = manifest.Relationships.Where(relationship => relationship.Kind == "projects-to").ToArray();

        projections.Should().HaveCount(2);
        projections.Select(registration => registration.ImplementationType).Distinct().Should().HaveCount(2);
        relationships.Should().HaveCount(2);
        relationships.Select(relationship => relationship.Id).Distinct().Should().HaveCount(2);
    }

    [Fact]
    public void CreateFlowManifest_ReportsUnknownFactoryEdgesAndExcludesCapturedPayloadValues()
    {
        const string sensitiveValue = "private-manifest-payload-should-not-appear";
        var services = new ServiceCollection();
        services.AddSingleton<IRequestHandler<PingRequest, string>>(_provider =>
        {
            _ = sensitiveValue;
            return new PingHandler();
        });
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();
        var manifest = reporter.CreateFlowManifest();
        var json = reporter.CreateFlowManifestJson();
        var registration = manifest.Registrations.Single(item => item.Category == "request-handler");
        var relationship = manifest.Relationships.Single(item => item.Kind == "handles-request");

        registration.ImplementationType.Should().BeNull();
        relationship.Target.Should().Be("unknown");
        relationship.Provenance.Confidence.Should().Be("unknown");
        json.Should().NotContain(sensitiveValue);
    }

    [Fact]
    public void CreateFlowManifest_StaysStableWhenUnorderedServiceDescriptorsMove()
    {
        static string CreateManifest(bool reverse)
        {
            var services = new ServiceCollection();
            if (reverse)
            {
                services.AddScoped<INotificationHandler<PingNotification>, PingNotificationHandler>();
                services.AddScoped<IRequestHandler<PingRequest, string>, PingHandler>();
                services.AddScoped<IObjectMappingRule, SampleMappingRule>();
            }
            else
            {
                services.AddScoped<IObjectMappingRule, SampleMappingRule>();
                services.AddScoped<IRequestHandler<PingRequest, string>, PingHandler>();
                services.AddScoped<INotificationHandler<PingNotification>, PingNotificationHandler>();
            }

            services.AddAstraFlowDiagnostics(options =>
            {
                options.ValidateRequestCoverage = false;
                options.ValidateMappingCatalog = false;
            });

            using var provider = services.BuildServiceProvider();
            return provider.GetRequiredService<IAstraFlowDiagnosticsReporter>().CreateFlowManifestJson();
        }

        CreateManifest(reverse: false).Should().Be(CreateManifest(reverse: true));
    }

    [Fact]
    public void CreateFlowManifest_ExcludesRegistrationsAddedAfterDiagnosticsCapture()
    {
        var services = new ServiceCollection();
        services.AddScoped<IRequestHandler<PingRequest, string>, PingHandler>();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });
        services.AddScoped<IRequestHandler<PingRequest, string>, DuplicatePingHandler>();

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        reporter.CreateFlowManifest().Registrations
            .Where(registration => registration.Category == "request-handler")
            .Should().ContainSingle();
    }

    [Fact]
    public void CreateMarkdownReport_ContainsRegistrationTables()
    {
        var services = CreateBaseServices();
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        var markdown = reporter.CreateMarkdownReport();

        markdown.Should().Contain("# AstraFlow Diagnostics Report");
        markdown.Should().Contain("## Request Handlers");
        markdown.Should().Contain(nameof(PingHandler));
    }

    [Fact]
    public void CreateReport_WithProjectionValidationFinding_ReportsProjectionFinding()
    {
        var services = new ServiceCollection();
        services.AddAstraFlowMapper([typeof(AstraFlowDiagnosticsTests)]);
        services.AddAstraFlowDiagnostics(options =>
        {
            options.ValidateRequestCoverage = false;
            options.ValidateMappingCatalog = false;
        });

        using var provider = services.BuildServiceProvider();
        var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();

        var report = reporter.CreateReport();

        report.Findings.Should().Contain(f =>
            f.Code == "AFP103" &&
            f.Severity == DiagnosticSeverity.Warning);
    }

    private static ServiceCollection CreateBaseServices()
    {
        var services = new ServiceCollection();
        services.AddOptions<MappingOptions>();
        services.AddScoped<IRequestHandler<PingRequest, string>, PingHandler>();
        services.AddScoped<INotificationHandler<PingNotification>, PingNotificationHandler>();
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(PassThroughBehavior<,>));
        services.AddScoped<IRequestPreProcessor<PingRequest>, PingPreProcessor>();
        services.AddScoped<IRequestPostProcessor<PingRequest, string>, PingPostProcessor>();
        services.AddScoped<IRequestExceptionAction<PingRequest, string, InvalidOperationException>, PingExceptionAction>();
        services.AddScoped<IRequestExceptionHandler<PingRequest, string, InvalidOperationException>, PingExceptionHandler>();
        services.AddScoped<IRequestExceptionAction<VoidPingRequest, InvalidOperationException>, VoidPingExceptionAction>();
        services.AddScoped<IRequestExceptionHandler<VoidPingRequest, InvalidOperationException>, VoidPingExceptionHandler>();
        services.AddScoped<IObjectMappingRule, SampleMappingRule>();
        services.AddScoped<IObjectMappingValidator, AstraFlowObjectMappingValidator>();
        services.AddSingleton<IProjection<SampleEntity, SampleResponse>, SampleProjection>();
        return services;
    }

    public sealed record PingRequest(string Value) : IRequest<string>;

    public sealed record VoidPingRequest(string Value) : IRequest;

    public sealed record MissingHandlerRequest : IRequest<string>;

    public sealed record PingNotification : INotification;

    public sealed class PingHandler : IRequestHandler<PingRequest, string>
    {
        public Task<string> Handle(PingRequest request, CancellationToken cancellationToken)
        {
            return Task.FromResult(request.Value);
        }
    }

    public sealed class VoidPingHandler : IRequestHandler<VoidPingRequest>
    {
        public Task Handle(VoidPingRequest request, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed class ManifestVoidBehavior : IRequestPipelineBehavior<VoidPingRequest>
    {
        public Task Handle(
            VoidPingRequest request,
            RequestHandlerDelegate next,
            CancellationToken cancellationToken)
        {
            return next();
        }
    }

    public sealed class VoidPingPostProcessor : IRequestPostProcessor<VoidPingRequest>
    {
        public Task Process(VoidPingRequest request, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed class SampleManifestPlanProvider : IMappingPlanProvider
    {
        public IReadOnlyCollection<MappingPlan> GetMappingPlans()
        {
            return
            [
                new MappingPlan(
                    typeof(SampleEntity).FullName!,
                    typeof(SampleResponse).FullName!,
                    [new MappingPlanMember("Name", "Name", "mapped", "Same-named member")],
                    [])
            ];
        }
    }

    public sealed class DuplicatePingHandler : IRequestHandler<PingRequest, string>
    {
        public Task<string> Handle(PingRequest request, CancellationToken cancellationToken)
        {
            return Task.FromResult($"duplicate:{request.Value}");
        }
    }

    public sealed class PingNotificationHandler : INotificationHandler<PingNotification>
    {
        public Task Handle(PingNotification notification, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed class ZFirstNotificationHandler : INotificationHandler<PingNotification>
    {
        public Task Handle(PingNotification notification, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed class ASecondNotificationHandler : INotificationHandler<PingNotification>
    {
        public Task Handle(PingNotification notification, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed class PassThroughBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public Task<TResponse> Handle(
            TRequest request,
            RequestHandlerDelegate<TResponse> next,
            CancellationToken cancellationToken)
        {
            return next();
        }
    }

    public sealed class PingPreProcessor : IRequestPreProcessor<PingRequest>
    {
        public Task Process(PingRequest request, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed class ZFirstPreProcessor : IRequestPreProcessor<PingRequest>
    {
        public Task Process(PingRequest request, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed class ASecondPreProcessor : IRequestPreProcessor<PingRequest>
    {
        public Task Process(PingRequest request, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed class PingPostProcessor : IRequestPostProcessor<PingRequest, string>
    {
        public Task Process(PingRequest request, string response, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed class PingExceptionAction
        : IRequestExceptionAction<PingRequest, string, InvalidOperationException>
    {
        public Task Execute(PingRequest request, InvalidOperationException exception, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed class PingExceptionHandler
        : IRequestExceptionHandler<PingRequest, string, InvalidOperationException>
    {
        public Task Handle(
            PingRequest request,
            InvalidOperationException exception,
            RequestExceptionHandlerState<string> state,
            CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed class VoidPingExceptionAction
        : IRequestExceptionAction<VoidPingRequest, InvalidOperationException>
    {
        public Task Execute(VoidPingRequest request, InvalidOperationException exception, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed class VoidPingExceptionHandler
        : IRequestExceptionHandler<VoidPingRequest, InvalidOperationException>
    {
        public Task Handle(
            VoidPingRequest request,
            InvalidOperationException exception,
            RequestExceptionHandlerState state,
            CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    public sealed record SampleEntity(Guid Id, string Name);

    public sealed record SampleResponse(Guid Id, string Name);

    public sealed class SampleMappingRule : IDeclaredObjectMappingRule
    {
        public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings { get; } =
        [
            ObjectMappingPair.Create<SampleEntity, SampleResponse>()
        ];

        public bool CanMap(Type sourceType, Type destinationType)
        {
            return sourceType == typeof(SampleEntity) && destinationType == typeof(SampleResponse);
        }

        public object? Map(object? source, Type destinationType, IMapper mapper)
        {
            var entity = (SampleEntity)source!;
            return new SampleResponse(entity.Id, entity.Name);
        }
    }

    public sealed class UndeclaredMappingRule : IObjectMappingRule
    {
        public bool CanMap(Type sourceType, Type destinationType)
        {
            return sourceType == typeof(SampleEntity) && destinationType == typeof(SampleResponse);
        }

        public object? Map(object? source, Type destinationType, IMapper mapper)
        {
            var entity = (SampleEntity)source!;
            return new SampleResponse(entity.Id, entity.Name);
        }
    }

    public sealed class SampleProjection : IProjection<SampleEntity, SampleResponse>
    {
        public Expression<Func<SampleEntity, SampleResponse>> Expression =>
            entity => new SampleResponse(entity.Id, entity.Name);
    }

    public sealed class NamedManifestProjection : INamedProjection<SampleEntity, SampleResponse>
    {
        public string Name => "manifest-named-projection";

        public Expression<Func<SampleEntity, SampleResponse>> Expression =>
            entity => new SampleResponse(entity.Id, entity.Name);
    }

    public sealed class OpenGenericPingHandler<TRequest, TResponse> : IRequestHandler<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        public Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken)
        {
            return Task.FromResult(default(TResponse)!);
        }
    }

    public sealed class RiskyProjection : IProjection<SampleEntity, SampleResponse>
    {
        public Expression<Func<SampleEntity, SampleResponse>> Expression =>
            entity => new SampleResponse(Guid.NewGuid(), entity.Name);
    }
}

export const packagesEn = {
  seo: {
    title: 'Packages',
    description:
      'Discover AstraFlow .NET packages, verify target frameworks and NuGet availability, and assemble an install plan.',
  },
  workspace: {
    heroEyebrow: 'A DIFFERENT WAY TO COMPOSE',
    heroTitleLead: 'Take the parts.',
    heroTitleAccent: 'Keep the control.',
    heroLead:
      'Explore {count} .NET packages. Switch from request handling to message delivery, then build an install plan for your project.',
    buildStack: 'Build your stack',
    browsePackages: 'Browse packages',
    assemblyEyebrow: '01 / THE ASSEMBLY BENCH',
    assemblyTitleLead: 'Compose only what',
    assemblyTitleAccent: 'your application needs.',
    assemblyCaptionLead: 'All {count} AstraFlow packages resolved with target frameworks, transitive references, and explicit',
    assemblyCaptionTail: 'build rules.',
    directoryEyebrow: '02 / COMPLETE PACKAGE DIRECTORY',
    directoryTitleLead: 'Specific tools.',
    directoryTitleAccent: 'Clear boundaries.',
    directoryCaption:
      'All {count} AstraFlow packages organized by architecture layer, target frameworks, and integration boundary.',
  },
  directory: {
    filterByLayer: 'Filter package directory by layer',
    all: 'All ({count})',
    filterLabel: 'Filter package directory',
    filterPlaceholder: 'Search by package, RabbitMQ, net10.0...',
    documentation: 'Documentation',
    stageInStack: '+ Stage in stack',
    noMatches: 'No packages match “{query}” in this layer.',
  },
  composer: {
    ariaLabel: 'AstraFlow Stack Composer',
    kicker: 'INTERACTIVE STACK COMPOSER · LATEST NUGET {version}',
    plannedOnly: 'Planned for {version}. Install commands appear after publication.',
    plannedSelection: 'Planned packages are excluded from the install plan.',
    packageCount: '{count} packages',
    directCount: '{count} direct',
    effectiveCount: '{count} effective',
    stagedLabel: 'Staged {label}',
    stagedPackages: 'Staged {packages}',
    presetActive: 'Preset active: {label}',
    minimal: 'Minimal',
    allCore: 'All Core',
    reset: 'Reset',
    minimalPreset: 'Minimal Mediator',
    allCorePreset: 'All Core',
    clearedPreset: 'Cleared',
    presets: 'Quick Architecture Presets',
    presetsAriaLabel: 'Quick architecture presets',
    searchAriaLabel: 'Filter {count} AstraFlow packages',
    searchPlaceholder: 'Search packages by name or capability...',
    filterByLayer: 'Filter selector by architecture layer',
    all: 'All ({count})',
    packageUnit: 'packages',
    packageUnitSingular: 'package',
    impliedReference: 'Implied ref',
    selected: 'Selected',
    readDocumentation: 'Read documentation for {packageId}',
    documentationTitle: 'Documentation for {packageId}',
    noMatches: 'No packages match “{query}”.',
    noPackagesStaged: 'No packages staged',
    toolsOnlyFrameworks: 'Compiler / Tool assets only (no runtime TFM lock)',
    stackTitle: 'LIVING ISOMETRIC STACK',
    installPlan: 'INSTALL PLAN',
    installPlanFormats: 'Install plan output formats',
    transitiveReferences: 'Transitive project references included:',
    outputFormatCli: '.NET CLI',
    outputFormatXml: 'PackageReference XML',
    outputFormatTool: '.NET Tool',
    outputFormatCombined: 'Combined',
    legendRuntime: 'Runtime',
    legendImpliedReference: 'Implied ref',
    legendCompilerAsset: 'Compiler asset',
    selectPackageToBuildStack: 'SELECT A PACKAGE TO BUILD STACK',
    emptyStackComment: '# Select one or more packages or choose an architecture preset.',
    toolInstallTabComment: '# AstraFlow.Cli installs via the .NET Tool CLI tab:',
    emptyNuGetSelectionComment: '# Select one or more NuGet packages.',
    toolInstallPromptComment:
      '# Select AstraFlow.Cli under Build-Time & Tooling to generate:\n# dotnet tool install --global AstraFlow.Cli --version {version}',
    stackWarnings: {
      overlapTitle: 'Convenience meta-package overlap',
      overlapMessage:
        '{metaPackageId} already includes {includedPackageIds} transitively. Keep only {metaPackageId} for the combined stack, or select focused packages without the meta-package.',
      privateAssetsTitle: 'PrivateAssets="all" required',
      privateAssetsMessage:
        '{packageIds} ship compiler assets. Keep PrivateAssets="all" on their PackageReference so those assets do not flow transitively.',
      generatorPairingTitle: 'Pair related packages',
      generatorPairingMessage:
        '{packageId} is designed for projects using {requiredPackageIds}.',
      toolInstallTitle: 'Install .NET tools separately',
      toolInstallMessage:
        '{packageIds} {count, plural, one {is} other {are}} installed with dotnet tool install, separately from application PackageReference entries.',
      testProjectBoundaryTitle: 'Separate test-project references',
      testProjectBoundaryMessage:
        'Add test support packages to test projects, separate from production runtime project files.',
      conventionsOptInTitle: 'Opt-in package boundary',
      conventionsOptInMessage:
        '{packageIds} require explicit registration and are not enabled implicitly.',
      hostFrameworkRequirementTitle: 'Host framework requirements',
      hostFrameworkRequirementMessage:
        '{count, plural, one {The selected integration requires {frameworkNames}.} other {The selected integrations require {frameworkNames}.}}',
    },
    packagesSelected: '{count} packages selected',
    sharedFrameworks: 'Shared TFMs:',
    copied: 'Copied ✓',
    copyOutput: 'Copy output',
    copiedStatus: 'Copied current install output to clipboard.',
    openPackageDocs: 'Open {packageName} docs',
    allPackagesDirectory: 'All {count} AstraFlow packages directory',
    stackVisualization: 'Isometric stack visualization showing {count} effective packages',
  },
  layers: {
    core: 'Core',
    mapping: 'Mapping & EF',
    'diagnostics-security': 'Diagnostics & Security',
    testing: 'Testing & Quality',
    tooling: 'Build-Time & Tooling',
    integrations: 'Framework Integrations',
  },
  releaseLabels: {
    planned: 'Planned · {version}',
    tool: '{version} · .NET Tool',
    privateAssets: '{version} · PrivateAssets="all"',
    published: '{version} · Published',
  },
  loom: {
    ariaLabel: 'AstraFlow interactive isometric module loom',
    chassisAriaLabel:
      'Interactive isometric capability modules docked onto the AstraFlow.Contracts chassis',
    modulesAriaLabel: 'AstraFlow capability modules',
    owningPackages: 'Owning packages',
    title: 'ISOMETRIC MODULE LOOM · CONTRACTS CHASSIS',
    liveStatus: '6 CAPABILITY PLANES · LIVE',
    foundationLabel: 'ASTRAFLOW.CONTRACTS · SHARED FOUNDATION',
    publishedStatus: 'Published · {version} NuGet',
    publishedToolingStatus: 'Published · {version} (PrivateAssets + .NET Tool)',
    plannedStatus: '{packageName} planned {version}',
    publishedPackageStatus: '{packageName} {version}',
    frameworksLabel: 'TFM: {frameworks}',
    privateAssetsSuffix: ' · PrivateAssets="all"',
    toolSuffix: ' · .NET Tool',
    viewLabel: 'Explore a package family',
    application: 'Application',
    messaging: 'Messaging',
    messageTitle: 'MESSAGE DELIVERY',
    messageFoundation: 'ASTRAFLOW.MESSAGING',
    messageDiagram: 'Messaging components connected to typed message contracts',
    messageModules: {
      contracts: { shortLabel: 'Messages', plateTitle: 'MESSAGES', name: 'Typed messages', summary: 'Define a delivery envelope and test a consumer in memory before connecting a broker.', docLabel: 'Try a local delivery' },
      mediator: { shortLabel: 'Bus', plateTitle: 'BUS', name: 'Scoped consumers', summary: 'Dispatch messages through ordered middleware. Bound concurrency and decide which failures should retry.', docLabel: 'Configure the bus' },
      mapper: { shortLabel: 'RabbitMQ', plateTitle: 'RABBITMQ', name: 'RabbitMQ transport', summary: 'Connect a worker to durable queues and confirm publication. The broker client stays optional for local consumers.', docLabel: 'Connect a worker' },
      diagnostics: { shortLabel: 'Outbox', plateTitle: 'OUTBOX', name: 'Durable delivery', summary: 'Record pending deliveries and replay them after a restart. Add the EF Core adapter separately for a relational transaction.', docLabel: 'Explore the outbox' },
      testing: { shortLabel: 'Workflows', plateTitle: 'WORKFLOW', name: 'Workflows and scheduling', summary: 'Correlate events with stored state, plan a follow-up and cancel it when the order changes.', docLabel: 'Follow a workflow' },
      tooling: { shortLabel: 'Checks', plateTitle: 'CHECKS', name: 'Delivery checks', summary: 'Inject a failure in a test and inspect delivery counts without collecting message bodies.', docLabel: 'Test message delivery' },
    },
    modules: {
      contracts: { shortLabel: 'Contracts', plateTitle: 'CONTRACTS', name: 'AstraFlow.Contracts Chassis', summary: 'Framework-neutral request, notification, stream, and pipeline abstractions with zero mediator runtime coupling.', docLabel: 'Contracts boundary docs' },
      tooling: { shortLabel: 'Generators & CLI', plateTitle: 'GEN + CLI', name: 'Generators, Analyzers & CLI', summary: 'Compile-time Roslyn diagnostics and opt-in [AstraGenerateMapping] source generators (PrivateAssets="all") plus the global `astraflow` CLI tool.', docLabel: 'Generators & CLI docs' },
      testing: { shortLabel: 'Testing', plateTitle: 'TESTING', name: 'Testing Harnesses & Assertions', summary: 'Runner-neutral FakeMediator, pipeline harnesses, and the AstraFlow.Assertions Should() API.', docLabel: 'Testing guide' },
      diagnostics: { shortLabel: 'Diagnostics', plateTitle: 'DIAGNOSTICS', name: 'Diagnostics, Security & Telemetry', summary: 'Deterministic registration snapshots, startup validation findings, shared sensitive-name redaction rules, and payload-free OpenTelemetry spans.', docLabel: 'Diagnostics & security' },
      mediator: { shortLabel: 'Mediator', plateTitle: 'MEDIATOR', name: 'Mediator & Request Pipelines', summary: 'Explicit single-handler dispatch, async streams, sequential/parallel notifications, pre/post processors, and pipeline behaviors.', docLabel: 'Mediator guide' },
      mapper: { shortLabel: 'Mapper', plateTitle: 'MAPPER', name: 'Explicit Mapper & Projections', summary: 'Declared IDeclaredObjectMappingRule pairs, named/parameterized IProjection expressions, opt-in conventions, and EF Core relational checks.', docLabel: 'Mapper & projections' },
    },
  },
  targetSummary: {
    runtime: '{frameworks}',
    compiler: '{frameworks} (analyzers/dotnet/cs compiler asset)',
    tool: '{frameworks} (.NET global/local tool)',
    template: '.NET SDK project template · dotnet new install',
  },
  packageProfiles: {
    'AstraFlow.Features': {
      shortName: 'Features',
      categoryLabel: 'Feature dispatch',
      roleSummary: 'Write a single operation and run it through the mediator pipeline.',
      capabilities: [
        'Dispatch plain input and output types',
        'Register each feature independently',
      ],
    },
    'AstraFlow.Templates': {
      shortName: 'Templates',
      categoryLabel: '.NET SDK templates',
      roleSummary: 'Create an editable API project using the .NET SDK.',
      capabilities: [
        'Install with dotnet new install',
        'Run dotnet new astraflow-api to create an application',
      ],
    },
    'AstraFlow.Authorization': {
      shortName: 'Authorization',
      categoryLabel: 'Request policies',
      roleSummary: 'Enforce a host-defined policy before invoking a handler.',
      capabilities: [
        'Check requests and stream access',
        'Filter stream items using scoped context',
      ],
    },
    'AstraFlow.Caching': {
      shortName: 'Caching',
      categoryLabel: 'Request policies',
      roleSummary: 'Cache responses by request key and caller-defined partition.',
      capabilities: [
        'Bound memory use with an entry limit',
        'Invalidate individual keys or an entire partition',
      ],
    },
    'AstraFlow.Resilience': {
      shortName: 'Resilience',
      categoryLabel: 'Request policies',
      roleSummary: 'Apply explicit failure policies at the sender boundary.',
      capabilities: [
        'Set cooperative timeouts and bounded retries',
        'Integrate host-owned transactions and idempotency',
      ],
    },
    'AstraFlow.Assertions.Http': {
      shortName: 'HTTP Assertions',
      categoryLabel: 'HTTP testing',
      roleSummary: 'Extend response assertions with JSON and Problem Details checks.',
      capabilities: [
        'Compare complete documents or a JSON Pointer',
        'Check exact validation fields without printing the payload',
      ],
    },
    'AstraFlow.Testing.AspNetCore': {
      shortName: 'API Test Host',
      categoryLabel: 'HTTP testing',
      roleSummary: 'Exercise ASP.NET Core middleware and routes in process.',
      capabilities: [
        'Create a dedicated host and HTTP client',
        'Seed and inspect state in separate scopes',
      ],
    },
    'AstraFlow.Messaging': {
      shortName: 'Messaging',
      categoryLabel: 'Message delivery',
      roleSummary: 'Connect typed message consumers to a transport of your choice.',
      capabilities: [
        'Exercise consumers through an in-memory bus',
        'Trace operations without recording message bodies',
      ],
    },
    'AstraFlow.Bus': {
      shortName: 'Typed bus',
      categoryLabel: 'Native messaging',
      roleSummary: 'Dispatch messages to scoped consumers with ordered middleware.',
      capabilities: [
        'Send to one handler or fan out locally',
        'Drain active work during shutdown',
      ],
    },
    'AstraFlow.Transport': {
      shortName: 'RabbitMQ transport',
      categoryLabel: 'Native messaging',
      roleSummary: 'Publish and receive typed JSON messages on durable RabbitMQ queues.',
      capabilities: [
        'Route through direct, topic or fanout exchanges with optional quorum queues',
        'Confirm sends and isolate failed deliveries',
      ],
    },
    'AstraFlow.Delivery': {
      shortName: 'Delivery policies',
      categoryLabel: 'Native messaging',
      roleSummary: 'Classify transient failures and limit retries.',
      capabilities: [
        'Bound attempts with cancellation',
        'Route exhausted deliveries to host code',
      ],
    },
    'AstraFlow.Workflows': {
      shortName: 'Workflows',
      categoryLabel: 'Native messaging',
      roleSummary: 'Correlate incoming events with durable state transitions.',
      capabilities: [
        'Detect duplicate event deliveries',
        'Stage outputs with state changes',
      ],
    },
    'AstraFlow.Scheduling': {
      shortName: 'Scheduling',
      categoryLabel: 'Native messaging',
      roleSummary: 'Schedule, cancel and dispatch deferred messages.',
      capabilities: [
        'Delay work until a UTC deadline',
        'Recover expired leases',
      ],
    },
    'AstraFlow.Outbox': {
      shortName: 'Outbox',
      categoryLabel: 'Native messaging',
      roleSummary: 'Store pending deliveries and coordinate replay.',
      capabilities: [
        'Persist local partitions across restarts',
        'Track receipts with workflow state',
      ],
    },
    'AstraFlow.Messaging.Testing': {
      shortName: 'Messaging tests',
      categoryLabel: 'Native messaging',
      roleSummary: 'Observe test deliveries without retaining their payloads.',
      capabilities: [
        'Inject deterministic faults',
        'Await bounded completion histories',
      ],
    },
    'AstraFlow.Messaging.Diagnostics': {
      shortName: 'Messaging diagnostics',
      categoryLabel: 'Native messaging',
      roleSummary: 'Observe bus lifecycle, latency and retries.',
      capabilities: [
        'Inspect local health snapshots',
        'Subscribe to activities and metrics',
      ],
    },
    'AstraFlow.Outbox.EntityFrameworkCore': {
      shortName: 'EF Core Outbox',
      categoryLabel: 'Message delivery',
      roleSummary: 'Stage outgoing messages alongside business changes in EF Core.',
      capabilities: [
        'Relay committed messages',
        'Record receipts to detect duplicate deliveries',
      ],
    },
    AstraFlow: {
      shortName: 'Convenience',
      categoryLabel: 'Meta-package',
      roleSummary:
        'Convenience umbrella entry combining AstraFlow.Contracts, AstraFlow.Mediator, and AstraFlow.Mapper via AddAstraFlow(...).',
      capabilities: [
        'Single PackageReference for apps using both mediator and explicit mapper',
        'Registers mediator and mapper via AddAstraFlow(...) without enabling conventions',
        'Keeps optional EF Core, ASP.NET Core, FluentValidation, and OpenTelemetry separate',
      ],
    },
    'AstraFlow.Contracts': {
      shortName: 'Contracts',
      categoryLabel: 'Mediator Core',
      roleSummary:
        'Framework-neutral mediator contracts (IRequest, IStreamRequest, INotification, ISender, IPublisher, pipelines) for shared assemblies.',
      capabilities: [
        'Zero runtime mediator implementation coupling in domain/contract assemblies',
        'Keeps AstraFlow.Mediator namespace for seamless source compatibility',
        'Supports netstandard2.0, net8.0, net9.0, and net10.0',
      ],
    },
    'AstraFlow.Mediator': {
      shortName: 'Mediator',
      categoryLabel: 'Mediator Core',
      roleSummary:
        'Explicit request, void command, async stream, notification, pipeline behavior, pre/post processor, and exception-flow dispatch.',
      capabilities: [
        'Resolves exactly one handler per request; fails explicitly on missing or duplicate handlers',
        'Sequential, Parallel, and BoundedParallel notification strategies',
        'Request pre/post processors and explicit exception actions/handlers',
      ],
    },
    'AstraFlow.Mapper': {
      shortName: 'Mapper',
      categoryLabel: 'Mapping Core',
      roleSummary:
        'Explicit object mapping rules (IDeclaredObjectMappingRule), startup catalog validation, named/parameterized projections, and secure ID abstractions.',
      capabilities: [
        'Explicit declared mapping pairs validated at startup',
        'Named and parameterized IProjection expressions with AFP diagnostics',
        'ISecureIdCodec and SecureIdMapper without coupling encryption keys',
      ],
    },
    'AstraFlow.Mapper.Conventions': {
      shortName: 'Conventions',
      categoryLabel: 'Mapping Extension',
      roleSummary:
        'Opt-in pair-by-pair convention mapping with deterministic mapping plans, constructor/record binding, and deny-by-default sensitive-member blocks.',
      capabilities: [
        'Never enabled implicitly; requires explicit pair/profile registration',
        'Produces deterministic IMappingPlanProvider inspection records',
        'AstraFlow 2.6.0 — AllowUnmappedSource records an intentional omission on one map. AFC003 identifies conflicting nested paths',
        'Uses AstraFlow.Security sensitive-name taxonomy to block secret fields',
      ],
    },
    'AstraFlow.Mapper.EntityFrameworkCore': {
      shortName: 'EF Core',
      categoryLabel: 'Mapping Integration',
      roleSummary:
        'Optional EF Core relational projection translation checks and parameterized validation targeting net10.0.',
      capabilities: [
        'Validates registered IProjection queries against EF Core relational model translation',
        'Detects unmapped entity sources and verifies parameterized projection samples at startup',
        'Keeps EF Core dependencies strictly out of AstraFlow.Mapper',
      ],
    },
    'AstraFlow.Diagnostics': {
      shortName: 'Diagnostics',
      categoryLabel: 'Inspection',
      roleSummary:
        'Framework-neutral registration snapshots, severity-coded findings, JSON/Markdown reports, and health summaries; AstraFlow 2.5.0 adds versioned partial flow manifests.',
      capabilities: [
        'AstraFlow 2.5.0: preserve DI registration order for behaviors, processors, and exception handlers',
        'AstraFlow 2.5.0: export partial request-flow snapshots with known/unknown relationships, projection metadata, and mapping plans',
        'Generates deterministic JSON and Markdown reports without inspecting payload values',
        'Provides HasErrors summary state without an ASP.NET Core dependency',
      ],
    },
    'AstraFlow.Security': {
      shortName: 'Security',
      categoryLabel: 'Security & Redaction',
      roleSummary:
        'Shared sensitive-name classification and redaction policy primitives consumed by OpenTelemetry, conventions, diagnostics, and generators.',
      capabilities: [
        'Default sensitive-name taxonomy for passwords, tokens, keys, credentials, salts, hashes',
        'AstraFlowRedactionPolicy with customizable replacement and taxonomies',
        'Zero external package dependencies; supports netstandard2.0 through net10.0',
      ],
    },
    'AstraFlow.Testing': {
      shortName: 'Testing',
      categoryLabel: 'Test Support',
      roleSummary:
        'Test-runner-neutral fakes (FakeMediator, FakeSender, FakePublisher), handler/pipeline harnesses, and AstraFlow mapping/diagnostics assertions.',
      capabilities: [
        'Exercise stream pipelines with StreamPipelineTestHarness and scoped requests with FeatureTestHarness',
        'No dependency on xUnit, NUnit, MSTest, or mocking frameworks',
        'HandlerTestHarness, PipelineTestHarness, and NotificationHandlerTestHarness',
        'Deterministic TestSecureIdCodec and projection plan assertions',
      ],
    },
    'AstraFlow.Assertions': {
      shortName: 'Assertions',
      categoryLabel: 'Test Support',
      roleSummary:
        'Framework-neutral assertion API (Should()) for object graphs, structural collection equivalency, XML structure, HTTP response metadata, nullable values, numeric precision, dates and durations, strings, typed collection and runtime-type sequence checks, ordered sequence membership and key ordering, dictionary content and mapping equality, exact runtime Type identity, async sequences with positive and negative ordering assertions, deferred actions and lazy iterator assertions, enums, GUIDs, sync/async exceptions, and explicit failure scopes; AstraFlow 2.5.0 adds timed async-enumeration checks.',
      capabilities: [
        'Zero AstraFlow runtime or test-runner package dependencies',
        'Value-free predicates, ordinal/wildcard/timeout-bounded regex matching, and safe failure messages',
        'AstraFlow 2.4.4 adds formatted reasons for type identity, comparisons, collection and dictionary checks, predicates, and sync/async exceptions, plus case-insensitive string NotContainEquivalentOf',
        'The published AstraFlow 2.4.5 patch adds formatted reasons for string prefixes and finite-timeout regex checks, nullable equality and inclusive comparisons, reference identity, and GUID inequality',
        'The published AstraFlow 2.4.6 release adds formatted context to non-nullable inclusive comparisons and null/presence checks to dictionary assertions',
        'Strict positive/negative assertions for integral, floating-point, and decimal values, with defined zero, NaN, and infinity behavior',
        'Nullable scalar, enum, numeric, temporal, and GUID assertions on all four targets; nullable DateOnly and TimeOnly checks are available on net8.0, net9.0, and net10.0',
        'Non-consuming Stream.Should() capability and seekable metadata checks on all four targets, with safe null/disposed/unsupported-metadata failures and propagated unexpected I/O errors',
        'Exact HaveContent(byte[]) and NotHaveContent(byte[]) stream comparisons use a fixed 4 KiB buffer; seekable streams restore position after success, mismatch, or read failure, while non-seekable streams are consumed',
        'HaveElementAt(index, expected) checks a zero-based sequence position with EqualityComparer<T>.Default, returns the matched item through Which, and enumerates only as far as the requested index',
        'HaveElementPreceding/HaveElementSucceeding check the immediate neighbor of the first matching pivot with EqualityComparer<T>.Default, stop after that neighbor, and omit compared values from failures',
        'Ordered sequence checks accept params or IEnumerable expectations: ContainInOrder/NotContainInOrder allow gaps, while ContainInConsecutiveOrder/NotContainInConsecutiveOrder require adjacency; duplicate expected items need distinct positions, default equality compares nulls, expected inputs must be finite, and each input is enumerated at most once',
        'StartWith and EndWith compare finite ordered prefixes or suffixes from params or IEnumerable inputs with an optional comparer; expected inputs and subjects are read at most once, prefix checks stop early, suffix checks reach the end, and failures omit compared values',
        'BeInAscendingOrderBy/BeInDescendingOrderBy check selected keys with an optional comparer; the selector runs once per item, ties pass, and failures report only the first failing index',
        'ContainEquivalentOf/NotContainEquivalentOf/AllBeEquivalentTo compare items structurally against one expected shape with per-call graph options; positive containment returns the matched item, all-item checks pass empty sequences, nested one-shot collections are snapshotted at most once across candidates, null subjects fail, and failures omit compared values',
        'Order-independent dictionary Equal/NotEqual over finite entry sequences uses default key/value equality and enumerates expected once; null expected sequences throw, null subjects fail, duplicate or null expected keys are rejected, and failures never print keys or values',
        'Mutable and read-only dictionaries support the full key, value, batch, count, same-count, and mapping assertion chain; lookups honor the dictionary comparer, while entry-sequence checks use default equality and safe failures',
        'Negative dictionary entry checks support exact key/value pairs and single-pass predicates; predicate failures omit compared keys and values',
        'Mutable dictionaries, read-only dictionaries, and IEnumerable<KeyValuePair<TKey,TValue>> use the ordinary Should() entry point; read-only dictionary checks preserve the dictionary comparer and pair-sequence assertions use default key equality with one subject pass',
        'AllBeAssignableTo/AllBeOfType generic and Type overloads distinguish assignability from exact runtime type; generic all-item checks return typed chains, while ContainItemsAssignableTo/NotContainItemsAssignableTo scan at most once',
        'Async action and function completion-timeout assertions that validate before invocation, do not cancel the operation, observe late faults, and return function results or the original wrapper as appropriate',
        'Captured exception assertions for exact or assignable types, immediate inner exception presence/type/message checks, typed chaining, and single-invocation Where/NotWhere predicates',
        'XML root, direct-child, attribute, ordinal element-value, and document/element tree-equivalence assertions on all four targets; equivalence compares expanded names and attribute sets, preserves child-node order, treats CDATA as text, and omits compared values from failures',
        'HTTP response status and response/content header assertions that never read or dispose content and omit header values, body text, and request URIs from failure messages',
        'Async HTTP response-body equality and ordinal substring assertions buffer content without disposing the response and omit expected and actual body text from failures',
        'Numeric precision and temporal assertions with supported-target-framework boundaries',
        'Structural equivalency shaped by expected public properties, with per-call type-wide and path-specific comparers, nested-path exclusions, ordered or unordered sequences, dictionary matching, cycle handling, safe mismatch paths, and bounded depth',
        'AssertionScope aggregates failures from explicitly checked synchronous and awaited asynchronous actions, with nested-scope forwarding',
        'IAsyncEnumerable<T> assertions on net8.0, net9.0, and net10.0 for comparer-aware uniqueness and duplicate membership, predicate checks, sequential per-item callbacks, ordered/consecutive subsequences, single-item, ordered equality, and expected producer-exception checks; acquired enumerators are cancellation-aware and disposed',
        'AstraFlow 2.5.0: CompleteWithinAsync, NotCompleteWithinAsync, ThrowWithinAsync<TException>, and NotThrowWithinAsync with cooperative cancellation and observed late faults',
        'AstraFlow 2.6.0 — formatted reasons for nullable BeOneOf or NotBeOneOf and distinct expected and actual values in enum equality failures',
        'NotContainInOrderAsync and NotContainInConsecutiveOrderAsync reject gapped or adjacent matches; both require a non-null subject, accept empty expectations, use default equality, consume finite expected inputs at most once, forward cancellation when acquiring the async enumerator, dispose it, and report only the ending index without item values',
        'FluentActions.Invoking/Awaiting/Enumerating and subject extensions defer operations until asserted; Task helpers are available on all targets, ValueTask subject Awaiting extensions on net8.0+, and lazy iterator factories are fully enumerated and disposed',
      ],
    },
    'AstraFlow.Analyzers': {
      shortName: 'Analyzers',
      categoryLabel: 'Build Tooling',
      roleSummary:
        'Compile-time Roslyn diagnostics for mediator contracts, handler coverage, singleton captive dependencies, and mapper/projection hazards.',
      capabilities: [
        'Ships Roslyn compiler assets under analyzers/dotnet/cs without runtime lib/ bloat',
        'Catches missing/duplicate/ambiguous requests and unsafe reverse maps at compile time',
        'Reference with PrivateAssets="all" in consuming projects',
      ],
    },
    'AstraFlow.Generators': {
      shortName: 'Generators',
      categoryLabel: 'Build Tooling',
      roleSummary:
        'Incremental Roslyn source generator for closed mediator DI registrations, mapper/projection metadata, and opt-in [AstraGenerateMapping] methods.',
      capabilities: [
        'Generates deterministic AddAstraFlowGeneratedMediatorRegistrations() and mapper metadata',
        'Opt-in [AstraGenerateMapping] with collections, [AstraValueConverter], and [AstraDerivedMapping]',
        'Reference with PrivateAssets="all" alongside AstraFlow.Mediator or AstraFlow.Mapper',
      ],
    },
    'AstraFlow.Cli': {
      shortName: 'CLI',
      categoryLabel: '.NET Tool',
      roleSummary:
        'Global/local .NET tool (`astraflow`) for inspecting handlers/mappings, validating, diffing, reviewing assertion migration candidates, scanning migrations, and exporting Mermaid/DOT/Canvas JSON graphs.',
      capabilities: [
        'Inspect streams finds stream declarations. Use feature add to preview an editable API and tests',
        'Relational request -> handler -> response Mermaid, pipeline, and event views',
        'AstraFlow 2.6.0 — resolve assertion types from existing project outputs without running builds',
        'AstraFlow 2.5.0: semantic diffs for saved Diagnostics flow manifests, with malformed v1 snapshots rejected',
        'Structured Canvas JSON, SARIF 2.1.0, Markdown, and JSON report exports',
        'Read-only assertion analysis can bind against an explicitly selected single-target project’s existing package compile assets without invoking MSBuild; verified ordinal string Be/NotBe mappings are separated from manual and unknown findings, and reports remain partial without build-condition evaluation',
        'Keeps its Roslyn syntax-analysis dependency in the CLI; AstraFlow.Assertions remains dependency-free',
        'Install as a .NET tool targeting net10.0, never as an app runtime dependency',
      ],
    },
    'AstraFlow.AspNetCore': {
      shortName: 'ASP.NET Core',
      categoryLabel: 'Boundary Integration',
      roleSummary:
        'Minimal API and controller helpers, endpoint filters, validation problem-details mapping, redacted diagnostics endpoints, and health summaries.',
      capabilities: [
        'Redacted diagnostics and health endpoints for ASP.NET Core net10.0 hosts',
        'ProblemDetails mapping for mediator/validation failures',
        'Stays strictly at the web boundary; domain assemblies never reference it',
      ],
    },
    'AstraFlow.FluentValidation': {
      shortName: 'FluentValidation',
      categoryLabel: 'Boundary Integration',
      roleSummary:
        'Pipeline validation behaviors running registered IValidator<TRequest> instances with fail-fast, aggregate, localization, and diagnostics support.',
      capabilities: [
        'Opt into validation before the first item of a mediator stream',
        'Fresh ValidationContext per validator prevents failure leakage across requests',
        'Supports fail-fast and aggregate validation error modes',
        'Targets net8.0, net9.0, and net10.0',
      ],
    },
    'AstraFlow.OpenTelemetry': {
      shortName: 'OpenTelemetry',
      categoryLabel: 'Observability',
      roleSummary:
        'Payload-free ActivitySource spans and Meter metrics for mediator dispatch, notifications, and mapper/projection validation with shared redaction.',
      capabilities: [
        'Measure duration, item counts and outcomes per stream enumeration',
        'Zero request/DTO payload capture; opt-in type-name tags and operation sampling',
        'Delegates redaction defaults to AstraFlow.Security policy',
        'Targets net8.0, net9.0, and net10.0',
      ],
    },
  },
  presetProfiles: {
    'local-consumers': {
      label: 'Scoped Consumers',
      summary: 'Dispatch work locally with ordered middleware and retry policies.',
      targetNote: 'net8.0 and later',
    },
    'rabbit-worker': {
      label: 'RabbitMQ Worker',
      summary: 'Publish over a broker and dispatch deliveries to scoped consumers.',
      targetNote: 'net8.0 and later',
    },
    'workflow': {
      label: 'Durable Workflow',
      summary: 'Coordinate a stored transition with deferred delivery through a shared outbox.',
      targetNote: 'net8.0 and later',
    },
    'ef-outbox': {
      label: 'EF Core Outbox',
      summary: 'Store pending messages with an EF Core transaction.',
      targetNote: 'net10.0',
    },
    'feature-starter': {
      label: 'API Starter',
      summary: 'Install the feature CLI and the separate .NET project template.',
      targetNote: 'net10.0',
    },
    'http-tests': {
      label: 'HTTP Tests',
      summary: 'Host an API in a test and assert on JSON or Problem Details.',
      targetNote: 'net10.0',
    },
    'validated-stream': {
      label: 'Validated Streams',
      summary: 'Validate a stream before enumeration and record per-stream telemetry.',
      targetNote: 'net8.0 and later',
    },
    'request-policies': {
      label: 'Request Policies',
      summary: 'Apply authorization and bounded caching before invoking handlers.',
      targetNote: 'net8.0 and later',
    },
    'cqrs-api': {
      label: 'CQRS Handlers Only',
      summary: 'Focused request/response dispatch and pipeline behaviors without object mapping.',
      targetNote: 'netstandard2.0 · net8.0 · net9.0 · net10.0',
    },
    'mediator-and-mapper': {
      label: 'Mediator + Explicit Mapper',
      summary: 'Convenience meta-package combining mediator dispatch and explicit declared mapping.',
      targetNote: 'netstandard2.0 · net8.0 · net9.0 · net10.0',
    },
    'efcore-read-models': {
      label: 'EF Core Read Models',
      summary: 'Explicit query projections with EF Core relational translation checks.',
      targetNote: 'Requires net10.0 for EF Core integration',
    },
    'conventions-security': {
      label: 'Opt-In Conventions + Security',
      summary: 'Pair-by-pair convention mapping plans backed by shared sensitive-name redaction policy.',
      targetNote: 'netstandard2.0 · net8.0 · net9.0 · net10.0',
    },
    'aot-generated-mapping': {
      label: 'AOT-Conscious Generators',
      summary: 'Explicit mediator/mapper core paired with compile-time source generators and analyzers.',
      targetNote: 'PrivateAssets="all" for compiler packages',
    },
    'diagnostics-observability': {
      label: 'ASP.NET Core + Telemetry',
      summary: 'Web host integration, FluentValidation pipeline, diagnostics reporting, OpenTelemetry, and CLI.',
      targetNote: 'Requires net10.0 for ASP.NET Core & CLI',
    },
    'test-project-suite': {
      label: 'Test Project Suite',
      summary: 'AstraFlow fakes, handler/pipeline harnesses, and fluent Should() assertions.',
      targetNote: 'Test projects only (xUnit, NUnit, MSTest, or TUnit)',
    },
  },
} as const;

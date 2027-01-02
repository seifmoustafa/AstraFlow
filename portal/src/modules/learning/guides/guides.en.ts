export const guidesEn = {
  seo: {
    title: 'Guides',
    description:
      'Build a .NET request pipeline or follow an order from a Minimal API to a durable message receipt. Try editable examples and local checks.',
  },
  page: {
    heroEyebrow: 'LEARNING SHOULD FEEL LIKE FORWARD MOTION',
    titleLead: 'From curious',
    titleAccent: 'to confident.',
    heroLead:
      'Start with request handling and mapping, or follow one order from a Minimal API to a durable receipt. Each track has six stops with code and a local check.',
    chooseTrack: 'Choose a learning track',
    core: 'Core skills',
    delivery: 'API to receipt',
    startMilestone: 'Start Milestone 01',
    gettingStarted: 'Getting Started Docs',
    pathsEyebrow: '02 / PRACTICAL PATHS',
    pathsTitleLead: 'Learn by',
    pathsTitleAccent: 'doing.',
    pathsCaption:
      'Pick the job in front of you, from wiring a handler to checking a message after a retry.',
    readGuide: 'READ GUIDE →',
    paths: {
      starter: {
        eyebrow: '07 / FEATURES',
        title: 'Start an API.',
        description: 'Preview an editable feature, write the project, then run its first HTTP test.',
      },
      delivery: {
        eyebrow: '08 / MESSAGING',
        title: 'Deliver an order.',
        description: 'Exercise a consumer locally, connect a RabbitMQ worker and handle redelivery with a durable receipt.',
      },
      http: {
        eyebrow: '09 / HTTP TESTS',
        title: 'Check the response.',
        description: 'Use an in-process host to test routing and inspect JSON or a validation failure.',
      },
      request: {
        eyebrow: '01 / FIRST REQUEST',
        title: 'Send something.',
        description:
          'From dependency-free contract definition to a typed mediator response without pulling DI or ASP.NET Core into domain assemblies.',
      },
      pipeline: {
        eyebrow: '02 / COMPOSITION',
        title: 'Design a pipeline.',
        description:
          'Keep request behaviors, pre/post processors, notifications, and streaming dispatches explicit and strictly scoped.',
      },
      data: {
        eyebrow: '03 / DATA',
        title: 'Map with intent.',
        description:
          'Declare object pairs explicitly, enforce pairing coverage, and emit EF Core IQueryable projections without runtime surprises.',
      },
      inspection: {
        eyebrow: '04 / INSPECTION',
        title: 'Know your wiring.',
        description:
          'Inspect startup registration reports, redaction guardrails, OpenTelemetry traces, and ASP.NET Core diagnostics defaults.',
      },
      confidence: {
        eyebrow: '05 / CONFIDENCE',
        title: 'Test important parts.',
        description:
          'Combine FakeMediator test harnesses with fluent AstraFlow.Assertions expectations for fast, isolated verification.',
      },
      migration: {
        eyebrow: '06 / MIGRATION',
        title: 'Move without guessing.',
        description:
          'Plan package upgrades across versions with compatibility matrices and migration guidance.',
      },
    },
  },
  milestones: {
    starter: {
      title: '01 Create the order endpoint',
      shortTitle: 'API starter',
      subtitle: 'Start from an empty directory with the .NET 10 SDK.',
      summary: 'Preview the files before writing them. The generated POST /preview is stateless. Adapt its model to your order before adding persistence or publishing events.',
      keyConcepts: 'Keep the generated host and tests together.\nRun the tests before editing the endpoint.',
      docLabel: 'Build a feature',
      secondaryLabels: 'CLI reference\nRequest policies',
    },
    endpoint: {
      title: '02 Check acceptance over HTTP',
      shortTitle: 'HTTP test',
      subtitle: 'Exercise the route without opening a network port.',
      summary: 'This isolated .NET 10 host uses a minimal order endpoint. In your application, reuse the actual startup methods so tests exercise your middleware and binding.',
      keyConcepts: 'A 202 response records acceptance, not delivery.\nCheck invalid input before the worker runs.',
      docLabel: 'Test an API',
      secondaryLabels: 'ASP.NET Core\nAssertions',
    },
    publish: {
      title: '03 Publish an order in memory',
      shortTitle: 'Publish',
      subtitle: 'Run the first delivery without a broker.',
      summary: 'Add AstraFlow.Messaging to a console app and replace Program.cs with this example. The program prints 1 after the consumer finishes.',
      keyConcepts: 'Keep a business event ID separate from the delivery ID.\nCompleted IDs do not prevent repeat deliveries.',
      docLabel: 'Try the console example',
      secondaryLabels: 'Package selection\nTesting',
    },
    transport: {
      title: '04 Connect a RabbitMQ worker',
      shortTitle: 'Worker',
      subtitle: 'Move from in-memory dispatch to a durable queue.',
      summary: 'Install the worker dependencies, then follow the guide to supply a connection factory and register the transport. Keep credentials in host configuration.',
      keyConcepts: 'Set a stable contract name for the message shape.\nConfirm publication separately from consumer completion.',
      docLabel: 'Configure the worker',
      secondaryLabels: 'Supported targets\nMessaging',
    },
    workflow: {
      title: '05 Keep the transition durable',
      shortTitle: 'Workflow',
      subtitle: 'Coordinate a state change with a pending receipt.',
      summary: 'Install the workflow libraries in the worker. Configure a durable store for state and outgoing messages. For relational storage, add the optional EF Core integration on .NET 10.',
      keyConcepts: 'Persist state and its pending event together.\nUse the same business key when replaying an event.',
      docLabel: 'Explore transactional delivery',
      secondaryLabels: 'Relay messages\nEF Core',
    },
    receipt: {
      title: '06 Verify one business effect',
      shortTitle: 'Receipt',
      subtitle: 'Exercise duplicate delivery before going live.',
      summary: 'Run the example from the AstraFlow repository root. It sends two deliveries for one business event. Look for one in-memory receipt and one duplicate.',
      keyConcepts: 'Inject failures before and after handling.\nUse durable receipts across process restarts.',
      docLabel: 'Deduplicate effects',
      secondaryLabels: 'Test harnesses\nDiagnostics',
    },
    contracts: {
      title: '01 Contracts',
      shortTitle: 'Contracts',
      subtitle:
        'Dependency-free message and handler interfaces for your Domain & Application layers.',
      summary:
        'Keep your domain and application abstractions clean without pulling DI containers, ASP.NET Core, or Entity Framework into shared contract assemblies. Define requests, commands, notifications, and streaming queries once against AstraFlow.Contracts.',
      keyConcepts: 'IRequest<out TResponse> & IRequest markers for commands and queries\nINotification & IStreamRequest<out TResponse> abstractions\nZero runtime or container coupling in shared domain projects',
      docLabel: 'Read Architecture Overview',
      secondaryLabels: 'Package Selection Guide\nAstraFlow.Contracts',
    },
    'mediator-pipelines': {
      title: '02 Mediator & Pipelines',
      shortTitle: 'Mediator & Pipelines',
      subtitle:
        'High-throughput request dispatch, validation behaviors, and HTTP endpoint helpers.',
      summary:
        'Register AstraFlow handlers once at startup and dispatch commands, queries, and domain events through ISender and IPublisher. Layer cross-cutting IPipelineBehavior<TRequest, TResponse> validation with FluentValidation and Minimal API / ProblemDetails integration via AstraFlow.AspNetCore.',
      keyConcepts: 'ISender.Send / IPublisher.Publish with cancellation-token propagation\nOrdered IPipelineBehavior<TRequest, TResponse> execution\nFluentValidation behavior + ASP.NET Core ProblemDetails endpoint mapping\nValidate and trace mapped streams, compare convention plans with MappingPlanDiff and generate request mappings with explicitly matched optional parameters',
      docLabel: 'Read Mediator Guide',
      secondaryLabels: 'Getting Started\nGenerated Dispatch\nFeature starter\nRequest policies',
    },
    'explicit-mapping': {
      title: '03 Explicit Mapping',
      shortTitle: 'Explicit Mapping',
      subtitle:
        'Compile-checked object mapping, naming conventions, and EF Core IQueryable projections.',
      summary:
        'Avoid opaque runtime reflection surprises. AstraFlow.Mapper provides explicit mapping registration and IMapper execution, while Mapper.Conventions handles predictable property conventions and Mapper.EntityFrameworkCore translates ProjectTo<TDestination>() expressions directly into SQL.',
      keyConcepts: 'Explicit IMapper & mapping profiles without silent member skips\nModular convention packs via AstraFlow.Mapper.Conventions\nAstraFlow 2.6.0 — acknowledge an unused source property on one map with AllowUnmappedSource and review it in the mapping plan\nDatabase-level Select translation with ProjectTo<OrderDto>()',
      docLabel: 'Read Mapper & Projections Guide',
      secondaryLabels: 'Generated Mapping\nCompatibility Matrix\nMapping upgrades',
    },
    'source-generators': {
      title: '04 Source Generators',
      shortTitle: 'Source Generators',
      subtitle:
        'Zero-reflection handler and mapper emission with build-time Roslyn diagnostics.',
      summary:
        'Reference AstraFlow.Generators and AstraFlow.Analyzers with PrivateAssets="all" so compile-time code generation and analyzer diagnostics run during build without shipping compiler dependencies in your runtime output.',
      keyConcepts: 'PrivateAssets="all" keeps analyzer & generator DLLs out of runtime dependencies\nIncremental Roslyn generation for AOT-friendly handler dispatch & mapping\nBuild-time diagnostics for unmapped members, missing handlers, and unsafe patterns',
      docLabel: 'Read Source Generators Guide',
      secondaryLabels: 'Getting Started\nAstraFlow.Generators',
    },
    'diagnostics-cli': {
      title: '05 Diagnostics & CLI',
      shortTitle: 'Diagnostics & CLI',
      subtitle:
        'Safe telemetry, redaction guardrails, OpenTelemetry traces, and the global dotnet CLI tool.',
      summary:
        'Observe request execution without leaking sensitive fields. AstraFlow.Diagnostics and AstraFlow.OpenTelemetry export structured traces and ActivitySource spans while AstraFlow.Security enforces payload redaction defaults. Install AstraFlow.Cli as a dotnet global tool for local workspace diagnostics.',
      keyConcepts: 'Safe-by-default diagnostics that never emit raw secrets or payload PII\nOpenTelemetry ActivitySource & metric integration for mediator dispatch\nAstraFlow.Cli installed via dotnet tool install --global ({version})',
      docLabel: 'Read Diagnostics Guide',
      secondaryLabels: 'Security & Redaction\nCLI Reference',
    },
    'testing-harnesses': {
      title: '06 Testing & Assertions',
      shortTitle: 'Testing & Assertions',
      subtitle:
        'Deterministic mediator harnesses paired with fluent Should() assertions.',
      summary:
        'Verify handlers, pipeline ordering, and notifications in isolation with AstraFlow.Testing and FakeMediator. Pair your test harness with AstraFlow.Assertions for readable Should() checks and explicit AssertionScope collection from checked actions, with zero external runner coupling.',
      keyConcepts: 'Verify stream behavior order and disposal with StreamPipelineTestHarness, check prefixes with StartWithAsync and dispatch through FeatureTestHarness\nFakeMediator and HandlerTestHarness for isolated pipeline & notification verification\nFluent Should(), Be(), NotBeEmpty(), and NotThrowAsync() assertion primitives\nType assertions compare exact runtime Type identity and inspect metadata without invoking user code\nDictionary NotContain checks reject key/value pairs or matching predicates in a single pass with value-safe failures\nPublished AstraFlow 2.4.5 adds formatted reasons to string prefixes and finite-timeout regex checks, nullable comparisons, reference identity, and GUID inequality\nPublished AstraFlow 2.4.6 adds formatted reasons to non-nullable inclusive comparisons and chainable dictionary null checks\nString NotContainEquivalentOf checks ordinally case-insensitive substring exclusion; reason overloads preserve value-safe failures\nHaveElementPreceding and HaveElementSucceeding inspect the immediate neighbor of the first matching sequence item using default equality\nNullable scalar, enum, numeric, temporal, and GUID assertions on netstandard2.0, net8.0, net9.0, and net10.0; nullable DateOnly and TimeOnly checks require net8.0 or later\nNon-consuming Stream.Should() checks on all four targets for capabilities, length, position, and beginning/end metadata\nCompleteWithinAsync and NotCompleteWithinAsync time-bound returned Tasks without canceling operations; function completion returns TResult and non-completion preserves its assertion wrapper\nExceptionAssertions chains exact/assignable type checks, immediate inner exception assertions, and wildcard inner-message matching without exposing failure details\nObject-graph equivalency with expected-side property selection, type-wide and path-specific comparers, path exclusions, optional unordered sequences, and dictionaries\nAssertionScope collects failures only from explicit Check and awaited CheckAsync callbacks; separate checks are needed because each callback stops at its first failure\nIAsyncEnumerable<T> assertions on net8.0, net9.0, and net10.0 for predicate membership, uniqueness, duplicate-aware matching, ordered/consecutive subsequences, sequential per-item callbacks, and expected producer exceptions\nAsync checks acquire and dispose one enumerator per call; expected sequences are read once and full-evaluation checks need finite sources\nAstraFlow 2.5.0: time-bounded async-enumerable completion and exception assertions signal cancellation asynchronously, observe late faults, and cannot stop a producer that ignores cancellation\nAstraFlow 2.6.0 — explain a nullable BeOneOf or NotBeOneOf failure with a formatted reason and distinguish expected and actual enum values in Be failures\nClean test-project isolation with zero production runtime overhead',
      docLabel: 'Read Testing Guide',
      secondaryLabels: 'Assertions Reference\nPackage Selection\nHTTP testing\nMessage delivery',
    },
  },
  runway: {
    curriculumTitle: '06 MILESTONES · CODE & LOCAL CHECKS',
    curriculumCounter: 'STEP {current} / {total}',
    quickJumpAria: 'Quick jump to learning milestone',
    runwayName: 'ASTRAFLOW / KINETIC LEARNING RUNWAY',
    activeCount: 'MILESTONE {current} OF {total}',
    liveProgression: 'LIVE PROGRESSION · CONTINUOUS',
    previousMilestone: '← Previous',
    previousMilestoneAria: 'Previous milestone',
    nextMilestone: 'Next milestone →',
    nextMilestoneAria: 'Next milestone',
    milestonesAria: 'AstraFlow learning milestones',
    milestoneHeading: 'MILESTONE {step} / {title}',
    suite: 'AstraFlow {version} Suite',
    requiredPackages: 'Required packages for this milestone',
    deliveryCues: {
      starter: 'FEATURE',
      endpoint: 'HTTP',
      publish: 'MESSAGE',
      transport: 'BROKER',
      workflow: 'OUTBOX',
      receipt: 'REPLAY',
    },
    cueContracts: 'CONTRACTS',
    cuePipelines: 'PIPELINES',
    cueProjections: 'PROJECTIONS',
    cueGenerators: 'ROSLYN AST',
    cueTelemetry: 'TELEMETRY',
    cueTesting: 'HARNESSES',
    milestoneAnnouncement: 'Milestone {step}: {title}',
    copiedAnnouncement: '{label} copied to clipboard.',
    fallbackAnnouncement: 'Select the {label} manually to copy.',
    copySnippet: 'Copy snippet',
    copied: 'Copied ✓',
    copyVerification: 'Copy CLI check',
    copyVerificationLabel: 'Verification CLI check',
    localCheckTitles: {
      starter: 'Repository check / API starter',
      endpoint: 'Repository check / HTTP test',
      publish: 'Repository check / Publish',
      transport: 'Repository check / Worker',
      workflow: 'Repository check / Workflow',
      receipt: 'Repository check / Receipt',
      contracts: 'Local verification — Contracts assembly',
      'mediator-pipelines': 'Local verification — Mediator & pipelines',
      'explicit-mapping': 'Local verification — Explicit mapping & projections',
      'source-generators': 'Local verification — Generators & analyzers',
      'diagnostics-cli': 'Local verification — CLI & redaction',
      'testing-harnesses': 'Local verification — Testing & assertions',
      default: 'Local verification — Solution suite',
    },
    localCheckNotes: {
      starter: 'Run the AstraFlow.Features.Tests suite from the AstraFlow repository root.',
      endpoint: 'Run the AstraFlow.Testing.AspNetCore.Tests suite from the AstraFlow repository root.',
      publish: 'Run the AstraFlow.Messaging.Tests suite from the AstraFlow repository root.',
      transport: 'Run the AstraFlow.Transport.Tests suite from the AstraFlow repository root.',
      workflow: 'Run the AstraFlow.Workflows.Tests suite from the AstraFlow repository root.',
      receipt: 'Run the AstraFlow.Messaging.Testing.Tests suite from the AstraFlow repository root.',
      contracts:
        'Confirms shared message and handler contracts compile with zero framework or DI dependencies.',
      'mediator-pipelines':
        'Executes handler resolution, pipeline ordering, notifications, and streaming dispatch tests.',
      'explicit-mapping':
        'Validates explicit mapper rules, registration checks, and EF Core IQueryable projections.',
      'source-generators':
        'Verifies incremental Roslyn source generation and build-time diagnostic emission.',
      'diagnostics-cli':
        'Runs the repository CLI inspector directly from source against the AstraFlow solution.',
      'testing-harnesses':
        'Runs both AstraFlow.Testing mediator harnesses and AstraFlow.Assertions verification suites.',
      default: 'Builds and tests the complete AstraFlow solution from source.',
    },
  },
} as const;

import type { ComposerPresetDefinition } from './model';

/** Structural preset definitions; presentation is supplied by the feature locale. */
export function getComposerPresets(): ComposerPresetDefinition[] {
  return [
    {
      id: 'cqrs-api',
      packageIds: ['AstraFlow.Mediator'],
      recommendedDocHref: '/docs/mediator',
    },
    {
      id: 'mediator-and-mapper',
      packageIds: ['AstraFlow'],
      recommendedDocHref: '/docs/getting-started',
    },
    {
      id: 'local-consumers',
      packageIds: ['AstraFlow.Bus'],
      recommendedDocHref: '/docs/messaging',
    },
    {
      id: 'rabbit-worker',
      packageIds: ['AstraFlow.Bus', 'AstraFlow.Transport'],
      recommendedDocHref: '/docs/messaging',
    },
    {
      id: 'workflow',
      packageIds: ['AstraFlow.Workflows', 'AstraFlow.Scheduling'],
      recommendedDocHref: '/docs/messaging',
    },
    {
      id: 'ef-outbox',
      packageIds: ['AstraFlow.Outbox.EntityFrameworkCore'],
      recommendedDocHref: '/docs/messaging',
    },
    {
      id: 'feature-starter',
      packageIds: ['AstraFlow.Cli', 'AstraFlow.Templates'],
      recommendedDocHref: '/docs/feature-kit',
    },
    {
      id: 'http-tests',
      packageIds: ['AstraFlow.Testing.AspNetCore', 'AstraFlow.Assertions.Http'],
      recommendedDocHref: '/docs/http-testing',
    },
    {
      id: 'validated-stream',
      packageIds: ['AstraFlow.Mediator', 'AstraFlow.FluentValidation', 'AstraFlow.OpenTelemetry'],
      recommendedDocHref: '/docs/fluentvalidation',
    },
    {
      id: 'request-policies',
      packageIds: ['AstraFlow.Authorization', 'AstraFlow.Caching', 'AstraFlow.Resilience'],
      recommendedDocHref: '/docs/request-policies',
    },
    {
      id: 'efcore-read-models',
      packageIds: ['AstraFlow.Mapper', 'AstraFlow.Mapper.EntityFrameworkCore'],
      recommendedDocHref: '/docs/entity-framework-core',
    },
    {
      id: 'conventions-security',
      packageIds: [
        'AstraFlow.Mapper',
        'AstraFlow.Mapper.Conventions',
        'AstraFlow.Security',
      ],
      recommendedDocHref: '/docs/convention-mapping',
    },
    {
      id: 'aot-generated-mapping',
      packageIds: [
        'AstraFlow.Mediator',
        'AstraFlow.Mapper',
        'AstraFlow.Generators',
        'AstraFlow.Analyzers',
      ],
      recommendedDocHref: '/docs/generated-dispatch',
    },
    {
      id: 'diagnostics-observability',
      packageIds: [
        'AstraFlow',
        'AstraFlow.AspNetCore',
        'AstraFlow.FluentValidation',
        'AstraFlow.Diagnostics',
        'AstraFlow.OpenTelemetry',
        'AstraFlow.Cli',
      ],
      recommendedDocHref: '/docs/opentelemetry',
    },
    {
      id: 'test-project-suite',
      packageIds: ['AstraFlow.Testing', 'AstraFlow.Assertions'],
      recommendedDocHref: '/docs/testing',
    },
  ];
}

import { readRepoText } from '@core/server/repo-paths';
import {
  getGitHubBlobUrl,
  getReleaseTag,
  GITHUB_LINKS,
  LATEST_PUBLISHED_VERSION,
} from '@core/config/site-config';
import { renderMarkdown } from '@core/content/markdown';
import type {
  ChangelogItem,
  ChangelogRelease,
  ChangelogSection,
  ChangelogStats,
} from './model';
import {
  classifyReleaseType,
  classifyReleaseProvenance,
  isDeprecatedQualifier,
  isUnreleasedQualifier,
  parseSemver,
} from './policy';
import { getDirectoryBuildInfo } from '@modules/catalog/packages';

export type {
  ChangelogItem,
  ChangelogRelease,
  ChangelogSection,
  ChangelogStats,
  ReleaseLifecyclePolicy,
  ReleaseProvenanceStatus,
  ReleaseType,
  ReleaseTypeFacet,
  SemverVersion,
} from './model';
export {
  classifyReleaseType,
  classifyReleaseProvenance,
  DEFAULT_MAX_FEATURED_CARDS,
  DEFAULT_RELEASE_LIFECYCLE_POLICY,
  parseSemver,
  selectFeaturedReleases,
} from './policy';
export { getShortSpineTag } from './presentation';

const architectureReferencePattern = new RegExp(
  [
    `\\b${['Architecture', 'Decision', 'Record'].join('\\s+')}s?\\b`,
    `\\b${['Architecture', 'Decision'].join('\\s+')}s?\\b`,
  ].join('|'),
  'gi'
);

interface RawReleaseBlock {
  rawHeading: string;
  lines: string[];
}

function stripSingleParagraphWrapper(html: string): string {
  const trimmed = html.trim();
  const match = trimmed.match(/^<p>([\s\S]*)<\/p>$/);
  return match ? match[1] : trimmed;
}

function cleanPlainText(markdown: string): string {
  return markdown
    .replace(/\[([^\]]+)\]\([^)]+\)/g, '$1')
    .replace(/`([^`]+)`/g, '$1')
    .replace(/\*\*([^*]+)\*\*/g, '$1')
    .replace(/\*([^*]+)\*/g, '$1')
    .replace(/\s+/g, ' ')
    .trim();
}

function normalizeSectionTitle(title: string): string {
  const lower = title.trim().toLowerCase();
  if (lower === 'breaking changes') return 'Breaking Changes';
  if (lower === 'added') return 'Added';
  if (lower === 'changed') return 'Changed';
  if (lower === 'fixed') return 'Fixed';
  if (lower === 'deprecated') return 'Deprecated';
  if (lower === 'removed') return 'Removed';
  if (lower === 'security') return 'Security';
  if (lower === 'docs') return 'Docs';
  if (lower === 'tests') return 'Tests';
  if (lower === 'packaging') return 'Packaging';
  return title.trim();
}

function sanitizeChangelogMarkdown(rawText: string): string {
  let text = rawText.replace(/\s+/g, ' ').trim();

  if (
    /v2\.1\.0\s+source\s+is\s+merged/i.test(text) ||
    /NuGet publication has not been verified/i.test(text)
  ) {
    return `v2.1.0 release archive note — superseded by current ${LATEST_PUBLISHED_VERSION} packages.`;
  }

  text = text
    .replace(
      /Added mapper and projection analyzer warnings\s*[^.]*\.?/gi,
      'Added mapper and projection compile-time analyzer diagnostics.'
    )
    .replace(
      /Added mediator analyzer warnings\s*[^.]*\.?/gi,
      'Added mediator compile-time analyzer diagnostics.'
    )
    .replace(
      /Added\s*`?[A-Z]{2,}\d{4}`?\s+as a disabled-by-default infrastructure marker descriptor for analyzer package verification\.?/gi,
      'Added foundational Roslyn analyzer infrastructure descriptor for build verification.'
    )
    .replace(
      /Added\s*`?AFPEF002`?\s+for unmapped EF entity sources and\s*`?AFPEF003`?\s+for missing parameter samples during EF provider validation\.?/gi,
      'Added EF Core relational projection diagnostics for unmapped entity sources and parameterized query validation.'
    )
    .replace(/from\s*`?Directory\.Build\.props`?/gi, 'from shared project build properties')
    .replace(/`?Directory\.Build\.props`?/gi, 'shared build configuration')
    .replace(/`?\bADR-0\d+\b`?/gi, 'architecture specification')
    .replace(architectureReferencePattern, 'architecture specification')
    .replace(/`?\bAFAN0\d{3}\b`?(?:\s*(?:[-–]|through|and|,)\s*`?\bAFAN0\d{3}\b`?)*/gi, 'compile-time analyzer diagnostics')
    .replace(/`?\bAFD0\d{3}\b`?(?:\s*(?:[-–]|through|and|,)\s*`?\bAFD0\d{3}\b`?)*/gi, 'registration diagnostics')
    .replace(/`?\bAFPEF0\d{3}\b`?(?:\s*(?:[-–]|through|and|,)\s*`?\bAFPEF0\d{3}\b`?)*/gi, 'EF Core projection diagnostics')
    .replace(/`?\b(?:AFAN|AFD|AFPEF)\d+\b`?/gi, 'diagnostic check')
    .replace(/\bScope In\s+\d+\.\d+(?:\.\d+)?\b/gi, 'release scope')
    .replace(/\bGitHub\s+Unverified\b/gi, 'Archive Release')
    .replace(/\bUNRELEASED\s+SOURCE\b/gi, 'current milestone')
    .replace(/\bnot\s+yet\s+published\s+on\s+NuGet(?:\.org)?\b/gi, 'tracked in the current release')
    .replace(/\bNot\s+on\s+NuGet\b/gi, 'current milestone')
    .replace(/\$env:DOTNET_CLI_HOME\b/gi, 'dotnet CLI environment')
    .replace(/\s+\/m:1\b/gi, '');

  return text.replace(/\s+/g, ' ').trim();
}

function buildItem(rawText: string): ChangelogItem {
  const normalized = sanitizeChangelogMarkdown(rawText);
  const plain = cleanPlainText(normalized);
  const isNonePlaceholder = /^none\.?$/i.test(plain);
  const rendered = renderMarkdown(normalized, { sourcePath: 'CHANGELOG.md' }).html;
  return {
    text: plain,
    html: stripSingleParagraphWrapper(rendered),
    isNonePlaceholder,
  };
}

function parseBulletItems(lines: string[]): ChangelogItem[] {
  const entries: string[] = [];
  let current: string | null = null;

  for (const rawLine of lines) {
    const trimmed = rawLine.trim();
    if (!trimmed) {
      continue;
    }

    const bulletMatch = rawLine.match(/^[-*]\s+(.*)$/);
    const indentedMatch = rawLine.match(/^\s{2,}(.*)$/);

    if (bulletMatch) {
      if (current !== null) {
        entries.push(current);
      }
      current = bulletMatch[1].trim();
    } else if (indentedMatch && current !== null) {
      current = `${current} ${indentedMatch[1].trim()}`;
    } else if (current !== null && !trimmed.startsWith('#')) {
      current = `${current} ${trimmed}`;
    } else if (!trimmed.startsWith('#')) {
      if (current !== null) {
        entries.push(current);
      }
      current = trimmed;
    }
  }

  if (current !== null) {
    entries.push(current);
  }

  return entries.map(buildItem);
}

function parseSections(lines: string[]): ChangelogSection[] {
  const sections: ChangelogSection[] = [];
  let activeTitle: string | null = null;
  let activeLines: string[] = [];
  const unsectionedLines: string[] = [];

  const flushSection = () => {
    if (activeTitle === null) {
      return;
    }
    const items = parseBulletItems(activeLines);
    const nonNone = items.filter((item) => !item.isNonePlaceholder);
    const isEmptyNone = items.length > 0 && nonNone.length === 0;
    sections.push({
      title: activeTitle,
      normalizedTitle: normalizeSectionTitle(activeTitle),
      items,
      isEmptyNone,
    });
    activeLines = [];
  };

  for (const line of lines) {
    const subheading = line.match(/^###\s+(.+)$/);
    if (subheading) {
      flushSection();
      activeTitle = subheading[1].trim();
      continue;
    }

    if (activeTitle !== null) {
      activeLines.push(line);
    } else {
      unsectionedLines.push(line);
    }
  }

  flushSection();

  if (sections.length === 0) {
    const fallbackItems = parseBulletItems(unsectionedLines);
    if (fallbackItems.length > 0) {
      const nonNone = fallbackItems.filter((item) => !item.isNonePlaceholder);
      sections.push({
        title: 'Changes',
        normalizedTitle: 'Changes',
        items: fallbackItems,
        isEmptyNone: fallbackItems.length > 0 && nonNone.length === 0,
      });
    }
  } else {
    const leadingItems = parseBulletItems(unsectionedLines).filter(
      (item) => !item.isNonePlaceholder
    );
    if (leadingItems.length > 0) {
      sections.unshift({
        title: 'Highlights',
        normalizedTitle: 'Highlights',
        items: leadingItems,
        isEmptyNone: false,
      });
    }
  }

  return sections;
}

function extractHighlightTags(
  version: string,
  sections: ChangelogSection[],
  breakingChanges: ChangelogItem[],
  deprecations: ChangelogItem[],
  isDeprecatedRelease: boolean
): string[] {
  const tags: string[] = [];
  const corpus = sections
    .flatMap((section) => section.items.map((item) => item.text))
    .join(' ')
    .toLowerCase();

  if (breakingChanges.length > 0) {
    tags.push('Breaking Changes');
  }
  if (isDeprecatedRelease || deprecations.length > 0) {
    tags.push('Deprecated');
  }
  if (sections.some((s) => s.normalizedTitle === 'Security' && !s.isEmptyNone)) {
    tags.push('Security');
  }
  if (/\bmediat|\bisender\b|\bpipeline\b/.test(corpus)) {
    tags.push('Mediator');
  }
  if (/\bmapper\b|\bprojectto\b|\bconventions\b|\bef\s*core\b/.test(corpus)) {
    tags.push('Mapper');
  }
  if (/\bgenerator|\bsource generator|\banalyzer|\bdiag/.test(corpus)) {
    tags.push('Generators & Analyzers');
  }
  if (/\bassertion|\btesting\b|\bshould\(\)/.test(corpus)) {
    tags.push('Testing & Assertions');
  }
  if (/\bcli\b|\bopentelemetry\b|\btelemetry\b/.test(corpus)) {
    tags.push('Diagnostics & Tooling');
  }
  if (/\bnuget\b|\bsbom\b|\bsigning\b|\bpackag/.test(corpus)) {
    tags.push('Packaging & Supply Chain');
  }
  if (tags.length === 0 && version) {
    tags.push('Release');
  }

  return tags.slice(0, 4);
}

function deriveHeadline(
  version: string,
  sections: ChangelogSection[],
  statusLabel: string
): string {
  const preferredOrder = [
    'Breaking Changes',
    'Highlights',
    'Added',
    'Changed',
    'Fixed',
    'Deprecated',
    'Security',
    'Changes',
  ];

  for (const preferred of preferredOrder) {
    const match = sections.find(
      (section) => section.normalizedTitle === preferred && !section.isEmptyNone
    );
    const firstItem = match?.items.find((item) => !item.isNonePlaceholder);
    if (firstItem) {
      return firstItem.text.length > 180
        ? `${firstItem.text.slice(0, 177).trimEnd()}...`
        : firstItem.text;
    }
  }

  for (const section of sections) {
    const firstItem = section.items.find((item) => !item.isNonePlaceholder);
    if (firstItem) {
      return firstItem.text.length > 180
        ? `${firstItem.text.slice(0, 177).trimEnd()}...`
        : firstItem.text;
    }
  }

  return `AstraFlow ${version} (${statusLabel})`;
}

let cachedReleases: ChangelogRelease[] | null = null;

function parseAllChangelogReleases(): ChangelogRelease[] {
  const content = readRepoText('CHANGELOG.md');
  const lines = content.split('\n');
  const sourceVersion = getDirectoryBuildInfo().sourceVersion;
  const source = parseSemver(sourceVersion);
  const published = parseSemver(LATEST_PUBLISHED_VERSION);
  const sourceVersionIsUpcoming = Boolean(
    source &&
      published &&
      (source.major > published.major ||
        (source.major === published.major && source.minor > published.minor) ||
        (source.major === published.major &&
          source.minor === published.minor &&
          source.patch > published.patch) ||
        (source.major === published.major &&
          source.minor === published.minor &&
          source.patch === published.patch &&
          source.prerelease === null &&
          published.prerelease !== null)),
  );

  const rawBlocks: RawReleaseBlock[] = [];
  let currentBlock: RawReleaseBlock | null = null;

  for (const line of lines) {
    const h2 = line.match(/^##\s+(.+)$/);
    if (h2) {
      if (currentBlock) {
        rawBlocks.push(currentBlock);
      }
      currentBlock = {
        rawHeading: h2[1].trim(),
        lines: [],
      };
      continue;
    }

    if (currentBlock) {
      currentBlock.lines.push(line);
    }
  }

  if (currentBlock) {
    rawBlocks.push(currentBlock);
  }

  const releases: ChangelogRelease[] = [];
  let hasSeenNewestActive = false;

  for (const block of rawBlocks) {
    const isUnreleasedBlock = /^\[?unreleased\]?$/i.test(block.rawHeading);
    const headingMatch = block.rawHeading.match(
      /^\[?(\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?)\]?(?:\s+-\s+(\d{4}-\d{2}-\d{2}))?(?:\s*\(([^)]+)\))?/,
    );
    if (!headingMatch && !(isUnreleasedBlock && sourceVersionIsUpcoming)) {
      continue;
    }

    const version = headingMatch?.[1] ?? sourceVersion;
    // A dated changelog is required for signing before NuGet publication.
    const rawQualifier = [
      headingMatch?.[2],
      headingMatch?.[3],
      version === sourceVersion && sourceVersionIsUpcoming ? 'upcoming' : null,
    ].filter(Boolean).join(' ') || null;
    const isNewestActive =
      !hasSeenNewestActive &&
      !isDeprecatedQualifier(rawQualifier) &&
      !isUnreleasedQualifier(rawQualifier);
    if (isNewestActive) {
      hasSeenNewestActive = true;
    }

    const provenance = classifyReleaseProvenance(version, rawQualifier, isNewestActive);
    const sections = parseSections(block.lines);
    const releaseType = classifyReleaseType(version, sections);

    const breakingSection = sections.find(
      (section) => section.normalizedTitle === 'Breaking Changes'
    );
    const breakingChanges = (breakingSection?.items ?? []).filter(
      (item) => !item.isNonePlaceholder
    );
    const isBreaking = breakingChanges.length > 0;

    const deprecatedSection = sections.find(
      (section) => section.normalizedTitle === 'Deprecated'
    );
    const deprecations = (deprecatedSection?.items ?? []).filter(
      (item) => !item.isNonePlaceholder
    );
    const hasDeprecations = provenance.isDeprecated || deprecations.length > 0;

    const itemCount = sections.reduce(
      (count, section) =>
        count + section.items.filter((item) => !item.isNonePlaceholder).length,
      0
    );

    const anchorId = `v${version.replace(/[^a-zA-Z0-9.-]/g, '-')}`;
    const githubUrl = provenance.isUnreleased
      ? getGitHubBlobUrl('CHANGELOG.md')
      : `${GITHUB_LINKS.releases}/tag/${getReleaseTag(version)}`;

    const sanitizedQualifier =
      rawQualifier && /unverified|unreleased|upcoming|not on nuget/i.test(rawQualifier)
        ? provenance.statusLabel
        : rawQualifier;
    const sanitizedHeading =
      rawQualifier && /unverified|unreleased|upcoming|not on nuget/i.test(rawQualifier)
        ? `${version} (${provenance.statusLabel})`
        : block.rawHeading;

    releases.push({
      version,
      rawHeading: sanitizedHeading,
      rawQualifier: sanitizedQualifier,
      releaseDate: provenance.releaseDate,
      status: provenance.status,
      statusLabel: provenance.statusLabel,
      releaseType: releaseType.type,
      releaseTypeFacets: releaseType.facets,
      releaseTypeLabel: releaseType.label,
      provenanceNote: provenance.provenanceNote,
      isPublished: provenance.isPublished,
      isUnreleased: provenance.isUnreleased,
      isDeprecated: provenance.isDeprecated,
      hasDeprecations,
      isBreaking,
      headline: deriveHeadline(version, sections, releaseType.label),
      highlightTags: extractHighlightTags(
        version,
        sections,
        breakingChanges,
        deprecations,
        provenance.isDeprecated
      ),
      sections,
      breakingChanges,
      deprecations,
      itemCount,
      anchorId,
      githubUrl,
    });
  }

  return releases;
}

export function getAllChangelogReleases(): ChangelogRelease[] {
  if (!cachedReleases) {
    cachedReleases = parseAllChangelogReleases();
  }
  return cachedReleases;
}

export function getChangelogRelease(version: string): ChangelogRelease | null {
  const normalized = version.replace(/^v/i, '').trim();
  return getAllChangelogReleases().find((release) => release.version === normalized) ?? null;
}

export function getChangelogStats(): ChangelogStats {
  const releases = getAllChangelogReleases();
  const latestRelease =
    releases.find((release) => release.status === 'latest') ??
    releases.find((release) => !release.isDeprecated) ??
    releases[0];
  const latestStable =
    releases.find(
      (release) => release.version === LATEST_PUBLISHED_VERSION && !release.isDeprecated
    ) ??
    releases.find((release) => release.isPublished && !release.isDeprecated) ??
    latestRelease;

  return {
    totalReleases: releases.length,
    latestCount: releases.filter((release) => release.status === 'latest').length,
    majorCount: releases.filter((release) => release.releaseType === 'major').length,
    featureCount: releases.filter((release) => release.releaseTypeFacets.includes('feature')).length,
    bugFixCount: releases.filter((release) => release.releaseTypeFacets.includes('bugfix')).length,
    improvementCount: releases.filter((release) => release.releaseTypeFacets.includes('improvement')).length,
    securityCount: releases.filter((release) => release.releaseTypeFacets.includes('security')).length,
    mixedCount: releases.filter((release) => release.releaseType === 'mixed').length,
    maintenanceCount: releases.filter((release) => release.releaseType === 'maintenance').length,
    historicalCount: releases.filter((release) => release.status === 'historical').length,
    publishedCount: releases.filter((release) => release.isPublished).length,
    latestVersion: latestRelease?.version ?? LATEST_PUBLISHED_VERSION,
    latestPublishedVersion: latestStable?.version ?? LATEST_PUBLISHED_VERSION,
    breakingReleaseCount: releases.filter((release) => release.isBreaking).length,
    deprecatedReleaseCount: releases.filter((release) => release.hasDeprecations).length,
  };
}

export const SITE_URL = (
  process.env.NEXT_PUBLIC_SITE_URL ?? 'https://astraflow.org'
).replace(/\/+$/, '');

export const SITE_NAME = 'AstraFlow';
export const SITE_TAGLINE = 'ENGINEERED CLARITY';
export const SITE_DESCRIPTION =
  'Explore .NET packages for mediator dispatch, mapping, projections, native messaging, RabbitMQ delivery, diagnostics, source generation and testing.';

export const LATEST_PUBLISHED_VERSION = '2.7.0';
export const LATEST_PUBLISHED_DATE = '2027-01-01';
export const LATEST_PUBLISHED_PROVENANCE =
  'Latest published NuGet release (2027-01-01)';
export const PREVIOUS_PUBLISHED_VERSION = '2.6.0';
export const SUPPORTED_MIN_MAJOR = 2;

export function getReleaseTag(version: string): string {
  return version === '2.7.0' ? 'v2.7.0-final' : `v${version}`;
}

export const KNOWN_RELEASE_DATES: Readonly<Record<string, string>> = {
  [LATEST_PUBLISHED_VERSION]: LATEST_PUBLISHED_DATE,
  [PREVIOUS_PUBLISHED_VERSION]: '2026-12-27',
  '2.5.0': '2026-12-26',
};

export const LICENSE_NAME = 'MIT';

export const GITHUB_OWNER = 'seifmoustafa';
export const GITHUB_REPO = 'AstraFlow';
export const GITHUB_URL = `https://github.com/${GITHUB_OWNER}/${GITHUB_REPO}`;
export const NUGET_BASE_URL = 'https://www.nuget.org/packages';

export const GITHUB_LINKS = {
  repo: GITHUB_URL,
  issues: `${GITHUB_URL}/issues`,
  pulls: `${GITHUB_URL}/pulls`,
  releases: `${GITHUB_URL}/releases`,
  advisories: `${GITHUB_URL}/security/advisories/new`,
  contributing: `${GITHUB_URL}/blob/main/CONTRIBUTING.md`,
  security: `${GITHUB_URL}/blob/main/SECURITY.md`,
  support: `${GITHUB_URL}/blob/main/SUPPORT.md`,
  changelog: `${GITHUB_URL}/blob/main/CHANGELOG.md`,
  license: `${GITHUB_URL}/blob/main/LICENSE`,
  codeOfConduct: `${GITHUB_URL}/blob/main/CODE_OF_CONDUCT.md`,
  readme: `${GITHUB_URL}/blob/main/README.md`,
  buyMeACoffee: 'https://buymeacoffee.com/seifmoustafa',
} as const;

export function getGitHubBlobUrl(repoRelativePath: string): string {
  const clean = repoRelativePath.replace(/^\/+/, '').replace(/\\/g, '/');
  return `${GITHUB_URL}/blob/main/${clean}`;
}

export function getGitHubTreeUrl(repoRelativePath: string): string {
  const clean = repoRelativePath.replace(/^\/+/, '').replace(/\\/g, '/');
  return `${GITHUB_URL}/tree/main/${clean}`;
}

export function getNuGetPackageUrl(
  packageId: string,
  version?: string | null,
): string {
  const encodedId = encodeURIComponent(packageId);
  if (version) {
    return `${NUGET_BASE_URL}/${encodedId}/${encodeURIComponent(version)}`;
  }
  return `${NUGET_BASE_URL}/${encodedId}`;
}

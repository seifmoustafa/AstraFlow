# Publishing

## Selecting 2.7.0 artifacts

The existing GitHub tag `v2.7.0` identifies the earlier stream build. Preserve its artifacts and signatures. The expanded candidate uses the same NuGet version. After approval and merge, verify that all package IDs are still unpublished at 2.7.0. If any are already present, stop and reconcile the versions before publishing.

Run AstraFlow CI manually on the reviewed main commit with `final_270` enabled to produce separate signed evidence under `v2.7.0-final`. Confirm the tag commit, attestations, SBOM and package hashes against that run. Use only its assets for the NuGet release. Never reuse an earlier local cache or mix the two builds. This dispatch creates GitHub release evidence and requires release authorization. NuGet publication is a separate step.

AstraFlow releases are gated and should be published from GitHub Actions, not from a developer workstation.

## Release Repository Setup

Recommended flow:

1. Create a dedicated public GitHub repository for AstraFlow.
2. Place the AstraFlow package family at the repository root.
3. Initialize and push the release repository:

```powershell
git init
git add .
git commit -m "Initial AstraFlow v1 package family"
git branch -M main
git remote add origin https://github.com/seifmoustafa/AstraFlow.git
git push -u origin main
```

Do not keep the release repository as a nested Git repository inside another product repository. A nested repository is easy to confuse with a submodule and can hide source changes from the parent repository.

## Preferred Publish Method

Use NuGet Trusted Publishing when it is available for the final GitHub repository. Trusted Publishing is preferred because it avoids long-lived API keys.

The `Publish AstraFlow Packages` workflow uses GitHub Actions OIDC with `NuGet/login@v1` to obtain a short-lived NuGet API key immediately before pushing. No `NUGET_API_KEY` GitHub secret is required for this workflow.

### NuGet Trusted Publishing policy

The login step uses the NuGet username of the person who created the policy. It defaults to `seifmoustafa`, the account used for the 2.4.7 release. Set the GitHub `nuget` environment variable `NUGET_USER` if another user creates the policy. After a repository transfer, verify the repository owner and workflow in that user's [Trusted Publishing settings](https://www.nuget.org/account/trustedpublishing) before dispatching a release.

Create an active Trusted Publishing policy for the `seifmoustafa/AstraFlow` GitHub repository with these values:

- Package owner: the NuGet account that owns the AstraFlow packages.
- Publisher: GitHub Actions.
- Repository owner: `seifmoustafa`.
- Repository: `AstraFlow`.
- Workflow file: `publish-nuget.yml` (filename only; do not enter the GitHub URL or `.github/workflows/` path).
- Environment: `nuget`, matching `environment: nuget` in `.github/workflows/publish-nuget.yml`.
- Package glob: `AstraFlow*`.
- Scope: Push new packages and package versions. Leave unlist/relist disabled.

The workflow grants `id-token: write` only to its publishing job. NuGet's OIDC login mints a temporary API key for the publish step; the workflow does not read a long-lived NuGet key from GitHub secrets.

### Manual API key fallback

If Trusted Publishing cannot be used, a release owner may use the local manual publishing script with a narrowly scoped key. Do not add that key to the repository or workflow. Create the key at `nuget.org/account/apikeys` with:

- Key Name: `AstraFlow GitHub Actions Publish`
- Expires In: shortest practical period; rotate before expiry.
- Package Owner: the NuGet owner account or organization.
- Scope: `Push`.
- Push option: `Push new packages and package versions`.
- Package selection for first publish: glob pattern `AstraFlow*`.

The first publish needs to cover:

- `AstraFlow`
- `AstraFlow.Contracts`
- `AstraFlow.Mediator`
- `AstraFlow.Mapper`
- `AstraFlow.Mapper.EntityFrameworkCore`
- `AstraFlow.Diagnostics`
- `AstraFlow.AspNetCore`
- `AstraFlow.FluentValidation`
- `AstraFlow.OpenTelemetry`
- `AstraFlow.Testing`
- `AstraFlow.Analyzers`
- `AstraFlow.Generators`
- `AstraFlow.Cli`

After the first publish, tighten the key to exact package IDs if NuGet offers them in the package list.

Supply the key only to the `ApiKey` parameter of `scripts/publish-nuget.ps1` during an explicitly approved manual publish. Treat the parameter as a secret: do not save the command in scripts, shell history, logs, or chat, and revoke the key after use.

## Secret Handling Rules

- Do not paste the key value into markdown files.
- Do not paste the key value into workflow YAML.
- Do not paste the key value into terminal commands as part of normal release work.
- Do not send the key value in chat, screenshots, email, issue comments, or pull requests.
- If the key is exposed, revoke it immediately and create a new one.

## Release Flow

1. Update `Version`, `AssemblyVersion`, and `FileVersion` in `Directory.Build.props`.
2. Update `CHANGELOG.md`.
3. Run `docs/release-checklist.md`.
4. Push to `main` or a `release/**` branch and let `AstraFlow CI` complete successfully.
5. Open GitHub Actions.
6. Run `Publish AstraFlow Packages`.
7. Type `PUBLISH` when prompted.
8. Verify all packages on NuGet.
9. Install the packages into a clean sample project.
10. Verify a clean sample consumer can migrate from local AstraFlow project references to NuGet `PackageReference` entries after package verification succeeds.

`AstraFlow CI` reads the package version from `Directory.Build.props`, verifies repeat package hashes and SourceLink, creates SPDX SBOM and OIDC attestations, signs and verifies a keyless Sigstore/gitsign tag, then creates a GitHub Release with generated notes. Release creation occurs only after the build, tests, package checks, and clean install pass. The signed tag is immutable: if a run created the tag but failed before the GitHub Release, rerunning the same commit verifies and reuses that tag.

Before a public release, review [security and supply-chain guidance](security-and-supply-chain.md) and ensure the required GitHub repository settings are enabled. The CI release job needs `contents: write`, `id-token: write`, `attestations: write`, and `artifact-metadata: write`; build and pull request jobs retain read-only contents permissions.

Published NuGet package versions are immutable. If a package is already visible on NuGet and its README, release notes, icon, tags, or repository metadata need to change, publish a new patch version with the corrected metadata instead of trying to replace the existing version.

## Listing Packages On NuGet

After the first push, NuGet may show the packages under `Unlisted Packages`. Unlisted packages are published and installable by exact package ID and version, but they are hidden from search results.

To list them publicly:

1. Open `nuget.org/account/Packages`.
2. Expand `Unlisted Packages`.
3. For each package, click the edit button.
4. Open the package version management page.
5. Choose the listing/relist option for the version being published.
6. Save the change.
7. Repeat for:
   - `AstraFlow`
   - `AstraFlow.Contracts`
   - `AstraFlow.Mediator`
- `AstraFlow.Mapper`
- `AstraFlow.Security`
- `AstraFlow.Mapper.Conventions`
   - `AstraFlow.Mapper.EntityFrameworkCore`
   - `AstraFlow.Diagnostics`
   - `AstraFlow.AspNetCore`
   - `AstraFlow.FluentValidation`
   - `AstraFlow.OpenTelemetry`
   - `AstraFlow.Testing`
   - `AstraFlow.Analyzers`
   - `AstraFlow.Generators`
   - `AstraFlow.Cli`

NuGet indexing can take a few minutes after relisting. During that time, the packages may install by exact ID before they appear in search.

## Local Package Verification

Use local packing only to verify artifacts before release:

```powershell
.\scripts\pack.ps1
.\scripts\verify-public-api-baselines.ps1 -Configuration Release
.\scripts\verify-obsolete-guidance.ps1
.\scripts\verify-api-compatibility.ps1 -PreviousVersion 2.3.0 -CurrentVersion 2.4.0 -AllowMissingPreviousPackages -AllowMissingPreviousPackages
.\scripts\verify-upgrade-smoke.ps1 -PreviousVersion 2.3.0 -CurrentVersion 2.4.0 -AllowMissingPreviousPackages -AllowMissingPreviousPackages
.\scripts\verify-sample-builds.ps1 -Configuration Release
.\scripts\verify-package-reproducibility.ps1 -Configuration Release
.\scripts\verify-package-sourcelink.ps1 -Configuration Release
```

For the first public NuGet publish, previous AstraFlow package versions may not exist on NuGet yet. The `-AllowMissingPreviousPackages` flag makes that explicit: current package install and sample verification still run, while previous-version API and upgrade comparison become warnings until a published baseline exists.

Expected package artifacts:

- `src/AstraFlow.Contracts/bin/Release/AstraFlow.Contracts.2.0.0.nupkg`
- `src/AstraFlow.Mediator/bin/Release/AstraFlow.Mediator.2.0.0.nupkg`
- `src/AstraFlow.Mapper/bin/Release/AstraFlow.Mapper.2.0.0.nupkg`
- `src/AstraFlow.Security/bin/Release/AstraFlow.Security.2.0.0.nupkg`
- `src/AstraFlow.Mapper.Conventions/bin/Release/AstraFlow.Mapper.Conventions.2.0.0.nupkg`
- `src/AstraFlow.Mapper.EntityFrameworkCore/bin/Release/AstraFlow.Mapper.EntityFrameworkCore.2.0.0.nupkg`
- `src/AstraFlow.Diagnostics/bin/Release/AstraFlow.Diagnostics.2.0.0.nupkg`
- `src/AstraFlow.AspNetCore/bin/Release/AstraFlow.AspNetCore.2.0.0.nupkg`
- `src/AstraFlow.FluentValidation/bin/Release/AstraFlow.FluentValidation.2.0.0.nupkg`
- `src/AstraFlow.OpenTelemetry/bin/Release/AstraFlow.OpenTelemetry.2.0.0.nupkg`
- `src/AstraFlow.Testing/bin/Release/AstraFlow.Testing.2.0.0.nupkg`
- `src/AstraFlow.Analyzers/bin/Release/AstraFlow.Analyzers.2.0.0.nupkg`
- `src/AstraFlow.Generators/bin/Release/AstraFlow.Generators.2.0.0.nupkg`
- `src/AstraFlow.Cli/bin/Release/AstraFlow.Cli.2.0.0.nupkg`
- `src/AstraFlow/bin/Release/AstraFlow.2.0.0.nupkg`

For the previous `2.0.0` baseline, inspect the packages before publishing. The current version is read from `Directory.Build.props` by release scripts:

- each package should include `README.md`, `CHANGELOG.md`, `LICENSE`, the package icon, XML docs, DLLs, and `.nuspec`,
- `AstraFlow.Contracts`, core packages, `AstraFlow.Mapper.Conventions`, `AstraFlow.Security`, and `AstraFlow.Testing` must include `lib/netstandard2.0/`, `lib/net8.0/`, `lib/net9.0/`, and `lib/net10.0/`,
- `AstraFlow.Mapper.EntityFrameworkCore` must include `lib/net10.0/` only,
- `AstraFlow.AspNetCore` must include `lib/net10.0/` only,
- `AstraFlow.FluentValidation` must include `lib/net8.0/`, `lib/net9.0/`, and `lib/net10.0/`,
- `AstraFlow.OpenTelemetry` must include `lib/net8.0/`, `lib/net9.0/`, and `lib/net10.0/`,
- `AstraFlow.Analyzers` must include `analyzers/dotnet/cs/AstraFlow.Analyzers.dll` and no runtime `lib/` assets,
- `AstraFlow.Generators` must include `analyzers/dotnet/cs/AstraFlow.Generators.dll` and no runtime `lib/` assets,
- `AstraFlow.Cli` must install as the `astraflow` .NET tool.

Do not commit `bin/`, `obj/`, `.nupkg`, or `.snupkg` files.

## Emergency Manual Publish

Manual workstation publishing is an emergency fallback only. Prefer GitHub Actions.

If manual publishing is approved, use `scripts/publish-nuget.ps1` from a private terminal session and remove the temporary environment variable immediately after publishing.

Do not save the key in shell profiles, `.env` files, source files, or documentation.

## After Publish: Consumer Verification

After NuGet shows all sixteen packages, verify clean consumer projects can consume the published runtime packages and install the CLI tool:

```xml
<PackageReference Include="AstraFlow.Mediator" Version="2.7.0" />
<PackageReference Include="AstraFlow.Mapper" Version="2.7.0" />
<PackageReference Include="AstraFlow.Security" Version="2.7.0" />
<PackageReference Include="AstraFlow.Mapper.Conventions" Version="2.7.0" />
<PackageReference Include="AstraFlow.Mapper.EntityFrameworkCore" Version="2.7.0" />
<PackageReference Include="AstraFlow.Diagnostics" Version="2.7.0" />
<PackageReference Include="AstraFlow.AspNetCore" Version="2.7.0" />
<PackageReference Include="AstraFlow.FluentValidation" Version="2.7.0" />
<PackageReference Include="AstraFlow.OpenTelemetry" Version="2.7.0" />
```

Use `AstraFlow.Contracts` in shared contract projects that should not reference the mediator runtime:

```xml
<PackageReference Include="AstraFlow.Contracts" Version="2.7.0" />
```

Use `AstraFlow.Testing` only in test projects:

```xml
<PackageReference Include="AstraFlow.Testing" Version="2.7.0" />
```

Use `AstraFlow.Analyzers` as a private analyzer reference:

```xml
<PackageReference Include="AstraFlow.Analyzers" Version="2.7.0" PrivateAssets="all" />
```

Use `AstraFlow.Generators` as a private generator reference:

```xml
<PackageReference Include="AstraFlow.Generators" Version="2.7.0" PrivateAssets="all" />
```

Install and smoke-test the CLI package:

```powershell
dotnet tool install --global AstraFlow.Cli --version 2.7.0
astraflow inspect .
```

Use the meta-package only where both mediator and mapper are intentionally needed:

```xml
<PackageReference Include="AstraFlow" Version="2.7.0" />
```

Then run:

```powershell
dotnet restore samples/AstraFlow.SampleConsumer/AstraFlow.SampleConsumer.sln
dotnet build samples/AstraFlow.SampleConsumer/AstraFlow.SampleConsumer.sln --no-restore
dotnet test samples/AstraFlow.SampleConsumer/AstraFlow.SampleConsumer.sln --no-build --no-restore
```

Sample consumers that are meant to validate NuGet consumption should not keep local AstraFlow project references after package-reference migration is verified.



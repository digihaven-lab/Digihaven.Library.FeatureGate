# Development

## Prerequisites

- The **.NET 10 SDK**, which builds both target frameworks.
- The **.NET 9 runtime**, to run the tests on `net9.0`. The tests run on both `net9.0` and `net10.0`.
- Nothing else: the integration tests use an in-process HTTP server (`TestServer`) and SQLite files, so no external
  service is needed.

## Build, test, pack

```
dotnet build -c Release
dotnet test -c Release
dotnet pack src/Digihaven.Library.FeatureGate -c Release -o artifacts
```

- Warnings are errors, in every project.
- The unit test project fails the build if line or branch coverage of the library assemblies drops below **90%**
  (coverlet).
- Also run `dotnet build` and `dotnet test` in **Debug**, the configuration your IDE uses, before pushing. A stale
  Release build can hide a change made in the IDE.
- Integration tests are timing-based: run the suite several times before declaring a change done.

## Architecture

Hexagonal with DDD, one project per layer and per adapter.

```
src/
├── Digihaven.Library.FeatureGate/                 composition root (the only package)
├── Digihaven.Library.FeatureGate.Domain/
├── Digihaven.Library.FeatureGate.Application/
├── Adapters/
│   ├── Driving/                                   call into the application
│   │   ├── Digihaven.Library.FeatureGate.Adapters.Driving.Hosting/
│   │   └── Digihaven.Library.FeatureGate.Adapters.Driving.HealthChecks/
│   └── Driven/                                    implement the application's driven ports
│       ├── Digihaven.Library.FeatureGate.Adapters.Driven.Configuration/
│       ├── Digihaven.Library.FeatureGate.Adapters.Driven.Http/
│       ├── Digihaven.Library.FeatureGate.Adapters.Driven.Database/
│       ├── Digihaven.Library.FeatureGate.Adapters.Driven.Serialization/
│       ├── Digihaven.Library.FeatureGate.Adapters.Driven.Randomness/
│       └── Digihaven.Library.FeatureGate.Adapters.Driven.Diagnostics/
└── Extensions/                                    companion packages, each depending on the main package
    ├── Digihaven.Library.FeatureGate.AspNetCore/  [FeatureGate] attribute and .RequireFeature(...) endpoint filter
    └── Digihaven.Library.FeatureGate.Testing/     in-memory IFeatureGate for the tests of applications
```

The folders don't change project names or namespaces: a type of
`src/Adapters/Driven/Digihaven.Library.FeatureGate.Adapters.Driven.Http/` is in namespace
`Digihaven.Library.FeatureGate.Adapters.Driven.Http`.

| Project                                     | Role                                                                                                                                      | References  |
|---------------------------------------------|-------------------------------------------------------------------------------------------------------------------------------------------|-------------|
| `Digihaven.Library.FeatureGate.Domain`      | Pure C# domain: features, behaviours, schedules, settings                                                                                 | nothing     |
| `Digihaven.Library.FeatureGate.Application` | Ports (`Ports.Driving`: `IFeatureGate`; `Ports.Driven`: `IFeatureValueProvider`, ...) and use cases                                       | Domain      |
| `...Adapters.Driving.Hosting`               | Driving adapter: the polling `BackgroundService`                                                                                          | Application |
| `...Adapters.Driving.HealthChecks`          | Driving adapter: the `FeatureGate` health check                                                                                           | Application |
| `...Adapters.Driven.Configuration`          | Driven adapter: reads `FeatureGate` from `IConfiguration` (catalog source)                                                                | Application |
| `...Adapters.Driven.Http`                   | Driven adapter: the `Http` remote source and its HTTP clients                                                                             | Application |
| `...Adapters.Driven.Database`               | Driven adapter: the `Database` remote source (ADO.NET)                                                                                    | Application |
| `...Adapters.Driven.Serialization`          | Driven adapter: parses remote JSON values                                                                                                 | Application |
| `...Adapters.Driven.Randomness`             | Driven adapter: random rolls                                                                                                              | Application |
| `...Adapters.Driven.Diagnostics`            | Driven adapter: logs (`[LoggerMessage]`, stable EventIds), metrics and traces (meter and activity source `Digihaven.Library.FeatureGate`) | Application |
| `Digihaven.Library.FeatureGate`             | Composition root: `AddFeatureGate`, `FeatureGateBuilder`, `FeatureGateHttpHandlers`. **The only packable project**                        | everything  |

- No adapter references another adapter. Driving adapters call the application; driven adapters implement its driven
  ports.
- Internal types stay internal and cross assemblies through `InternalsVisibleTo` (`src/Directory.Build.props`), so the
  public API is the same as a single assembly's.
- Every type lives in the namespace of its project, and no type is declared in a `Microsoft.*` namespace.
- Architecture tests check the real reference graph between assemblies, the namespace of every type, and that each
  driven adapter implements a driven port.
- Extensions reference only the main package's `Domain`, `Application` and composition root, never an adapter, and no
  assembly of the main package references an extension.

## Packaging

- The main package is built from the main project only. It **bundles** the 10 other assemblies, and their XML docs, in
  `lib/<tfm>/`.
- The **extension packages** (`src/Extensions/`) are packed separately. Each one holds its own assembly, depends on the
  main package at the same version, and uses only the public API: it references the main project normally (the package
  dependency) and `Application`/`Domain` with `PrivateAssets="all"` (compilation only). They are not in the
  `InternalsVisibleTo` list.
- The package metadata shared by every package (authors, licence, repository, README and LICENSE files) lives in
  `src/Directory.Build.props`.
- Its dependencies are only `Microsoft.Extensions.*` packages. The release pipeline fails if an assembly is missing.
- Those dependencies are **version ranges** in `Directory.Packages.props`, limited to the major version of each target
  framework: `[9.0.0, 10.0.0)` for `net9.0` and `[10.0.0, 11.0.0)` for `net10.0`. Applications that already use
  another patch or minor of `Microsoft.Extensions.*` are never forced to upgrade, and a `net9.0` application never gets
  the .NET 10 packages through this library. The library projects compile against the floor. Packages used only by
  tests, the sample and benchmarks stay pinned.
- Every package ships **its own README**, picked by `PackageReadmeSource` in `src/Directory.Build.props`: the
  `README.md` next to the project file when there is one (each extension: `src/Extensions/<Project>/README.md`),
  otherwise the root `README.md` (the main package). The usage of an extension lives only in its README; the root
  README summarises it and links to it. A new extension package needs its own `README.md`, titled `# <PackageId>`.
  Packed READMEs use absolute links only (relative links are broken on nuget.org). `check-packages.sh` checks the
  title and the links of each packed README.
- It contains `README.md` and `LICENSE.md`, and declares `LICENSE.md` as its licence file (`PackageLicenseFile`), as
  every extension package does. It never uses a licence expression: nuget.org accepts expressions only for licences
  approved by the OSI or the FSF, and rejects `PolyForm-Small-Business-1.0.0` at push time.
- Every library assembly embeds its PDB (`DebugType=embedded` in `src/Directory.Build.props`): debuggers can step into
  all bundled assemblies without a symbol package.
- With project references (the sample, the tests), the main project doesn't expose its inner projects
  (`PrivateAssets="all"`, because they are bundled in its package), so those projects reference them explicitly.

## Tests

| Project                                                 | Content                                                                                                                                                                                                                                |
|---------------------------------------------------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `tests/Digihaven.Library.FeatureGate.UnitTests`         | One project. A class in namespace `Digihaven.Library.FeatureGate.<Sub>` is tested in `UnitTests/<Sub as folders>/<Class>Tests.cs`, e.g. `UnitTests/Adapters/Driven/Http/HttpFeatureValueProviderTests.cs`. It holds the coverage gate. |
| `tests/Digihaven.Library.FeatureGate.IntegrationTests`  | Organised by scenario: registration, hot reload, HTTP and database sources, custom providers, message handlers, polling, health checks, observability, ASP.NET Core endpoints, the Testing package                                     |
| `tests/Digihaven.Library.FeatureGate.ArchitectureTests` | Assembly reference graph, type placement, driven ports, domain immutability                                                                                                                                                            |

The test stack is xUnit v3, Shouldly, NSubstitute, `FakeTimeProvider` and NetArchTest. Test names follow
`Method_Scenario_ExpectedResult`.

- The test projects use the `xunit.v3.mtp-off` package: `dotnet test` runs them through VSTest
  (`xunit.runner.visualstudio`), which the coverlet.msbuild gate and the CI trx logger need. Don't switch to
  Microsoft.Testing.Platform without moving the coverage gate too.
- Pass `TestContext.Current.CancellationToken` to every call that accepts a token (analyzer xUnit1051, an error here).

## Mutation testing

[Stryker.NET](https://stryker-mutator.io/docs/stryker-net/introduction/) changes the library code (mutants) and runs the
**unit tests** against each change: a mutant that no test kills points at a weak test. Coverage says a line ran; the
mutation score says the tests would notice if it were wrong.

```
dotnet tool restore
bash .github/scripts/mutation-testing.sh StrykerOutput              # every library project (a few minutes)
bash .github/scripts/mutation-testing.sh StrykerOutput Domain       # one project (name filter)
```

- Reports: `StrykerOutput/<project>/reports/mutation-report.html` (open it in a browser), and
  `StrykerOutput/summary.md`.
- The pull request pipeline runs it as a separate job and posts the summary as a comment. It is **informative**: it
  never fails the pull request. Thresholds (`tests/Digihaven.Library.FeatureGate.UnitTests/stryker-config.json`): 80%
  high, 60% low, no break.
- Stryker runs once per project, with the unit tests only: in solution mode it can't restrict the test projects, and the
  integration tests are timing-based.
- The script sets `MutationTesting=true`, which switches the test projects to the Microsoft Testing Platform flavour of
  xUnit v3 (`xunit.v3` instead of `xunit.v3.mtp-off`). Stryker's `mtp` runner needs it: with the VSTest flavour, xUnit
  v3 runs the tests in a child process that Stryker can't switch mutants in, and every mutant "survives". After a
  mutation run, the next normal build restores the VSTest flavour again. Stryker flags its `mtp` runner as a preview: if
  a score looks wrong (for example 0 killed), check the "Number of tests found" and coverage lines of the log first.

## Benchmarks

`benchmarks/Digihaven.Library.FeatureGate.Benchmarks` (BenchmarkDotNet) measures the read path through the public API,
for every feature type, with and without a metrics listener. CI builds it but never runs it: results depend on the
machine.

```
dotnet run -c Release -f net10.0 --project benchmarks/Digihaven.Library.FeatureGate.Benchmarks -- --filter "*"
dotnet run -c Release -f net10.0 --project benchmarks/Digihaven.Library.FeatureGate.Benchmarks -- --filter "*" --runtimes net9.0 net10.0
```

- Use `--job short` for a quick comparison, and `--filter "*Sticky*"` to run a subset.
- Without a metrics listener, non-sticky reads must allocate nothing: check the `Allocated` column after changing the
  read path.
- The project targets both frameworks because the project BenchmarkDotNet generates under `bin/` inherits
  `Directory.Build.props`.

## CI/CD (GitHub Actions)

Three pipelines that never run on the same event:

| Pipeline                            | Trigger                                                      | Runs                                                                                                                                                                                                                                                                                                                                       |
|-------------------------------------|--------------------------------------------------------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `Branch` (`branch.yml`)             | push to a branch **without** an open pull request            | build (warnings as errors), unit (coverage gate), architecture and integration tests                                                                                                                                                                                                                                                       |
| `Pull request` (`pull-request.yml`) | pull request opened or updated                               | the same basics, plus PR comments: test report, coverage report, dependency report (architecture tests + vulnerable, deprecated and outdated packages), Conventional Commits check and changelog preview                                                                                                                                   |
| `Release` (`release.yml`)           | push of a `vX.Y.Z` or `vX.Y.Z-pre` tag on the default branch | everything above, then packs the main and extension packages, checks their content (`.github/scripts/check-packages.sh`), publishes them to **nuget.org** with trusted publishing, creates the GitHub Release, then tries to commit `CHANGELOG.md` (blocked by `master-protection`, see [Changelog and releases](#changelog-and-releases)) |

### Repository rules (GitHub rulesets)

Three rulesets protect the repository (**Settings → Rules → Rulesets**). They apply to everyone: only the release tags
have a bypass (repository administrators).

| Ruleset             | Applies to                                                                                | Rules                                                                                                                                                                                                                                                                                        |
|---------------------|-------------------------------------------------------------------------------------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `master-protection` | the default branch (`master`)                                                             | changes only through a pull request: 1 approval (code owners included), approvals dismissed on a new push, conversations resolved; GitHub code quality "error" findings block the merge; linear history (squash or rebase, no merge commit); signed commits only; no force push, no deletion |
| `branch-naming`     | every branch except `feature/**`, `fix/**`, `hotfix/*`, `refactor/*`, `docs/*`, `chore/*` | creating, updating and deleting such a branch is refused: only those prefixes can be pushed                                                                                                                                                                                                  |
| `release-tags`      | the release tags `vX.Y.Z` and `vX.Y.Z-pre`                                                | creating, updating and deleting them is restricted to repository administrators (bypass); a release tag can't be moved or force-pushed                                                                                                                                                       |

Consequences:

- Work on a `feature/`, `fix/`, `hotfix/`, `refactor/`, `docs/` or `chore/` branch, push it (the `Branch` pipeline
  runs), then open a pull request (the `Pull request` pipeline runs instead).
  See [CONTRIBUTING.md](../CONTRIBUTING.md#making-a-change).
- Pushing to `master` fails with `GH013: Repository rule violations found`, whoever you are.
- Commits must be signed to reach `master`. **Squash and merge** produces one commit signed by GitHub, whose message
  should be the Conventional Commit of the pull request (it feeds the changelog).
- Only an administrator can push a release tag, which starts the `Release` pipeline.

### Publishing to nuget.org (trusted publishing)

The release pipeline logs in with [trusted publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing):
the `NuGet/login` action exchanges the GitHub OIDC token of the run for a short-lived API key, so no API key is stored
in the repository. One-time setup:

1. On nuget.org, under the account that owns the packages, add a **trusted publishing policy** for repository
   `digihaven-lab/Digihaven.Library.FeatureGate` and workflow file `release.yml` (no environment). Its scopes must
   allow pushing **new packages** as well as new versions, with a glob that matches every package ID (for example
   `Digihaven.Library.FeatureGate*`); otherwise the push fails with a 403.
2. In the GitHub repository, add the **variable** (not a secret) `NUGET_USER` with that nuget.org profile name.
3. Optionally, reserve the `Digihaven.` package ID prefix on nuget.org.

To check the packages locally before tagging:

```
dotnet build -c Release -p:Version=1.2.3
dotnet pack Digihaven.Library.FeatureGate.slnx -c Release --no-build -p:Version=1.2.3 -o artifacts
bash .github/scripts/check-packages.sh artifacts 1.2.3
```

Besides the assemblies and dependencies, the script checks that every package declares `LICENSE.md` as its licence
file, so a package that nuget.org would reject for its licence fails before anything is pushed. It also checks that
each package ships its own README (titled with its package id) with absolute links only.

### Changelog and releases

`CHANGELOG.md` and the release notes are generated by [git-cliff](https://git-cliff.org) (`cliff.toml`) from
**Conventional Commits** (`feat(scope): ...`, `fix: ...`, `feat!: ...` for breaking changes). The pull request pipeline
rejects commits that don't follow the convention, because they would be missing from the changelog. Never edit
`CHANGELOG.md` by hand.

To release, an administrator (see `release-tags` above) tags a commit of the default branch:

```
git switch master
git pull
git tag -s v1.0.0 -m "v1.0.0"
git push origin v1.0.0
```

The tag must point to a commit of `master` (the pipeline checks it) and can't be moved or deleted afterwards: to fix a
bad release, publish a new version.

**Known limitation:** the last step of `release.yml` commits the generated `CHANGELOG.md` straight to `master` as
`github-actions[bot]`. `master-protection` refuses that push (pull request required, signed commits, no bypass), so this
step fails, after the packages and the GitHub Release are published. The release notes are still in the GitHub Release.
Until the step is changed (open a pull request instead, or stop committing the file) or GitHub Actions gets a bypass on
`master-protection`, `CHANGELOG.md` in the repository is not updated by releases.

See also [Installation](../README.md#installation), [Contributing](../CONTRIBUTING.md) and
the [rules and constraints](rules-and-constraints.md).
